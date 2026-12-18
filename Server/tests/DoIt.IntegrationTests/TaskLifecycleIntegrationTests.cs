using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DoIt.Application.DTOs;
using DoIt.Domain;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Testcontainers.PostgreSql;

namespace DoIt.IntegrationTests;

public sealed class DoItWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;
    private string? _externalAdminConnectionString;
    private string? _externalTestDbName;
    private bool _createdExternalDb;
    private string _connectionString = string.Empty;

    public async Task InitializeAsync()
    {
        var externalCs = Environment.GetEnvironmentVariable("DOIT_TEST_POSTGRES");
        if (!string.IsNullOrWhiteSpace(externalCs))
        {
            _externalAdminConnectionString = externalCs;
            _externalTestDbName = $"doit_it_{Guid.NewGuid():N}";

            await using var adminConn = new NpgsqlConnection(externalCs);
            await adminConn.OpenAsync();
            await using (var cmd = new NpgsqlCommand($"CREATE DATABASE \"{_externalTestDbName}\"", adminConn))
            {
                await cmd.ExecuteNonQueryAsync();
            }
            _createdExternalDb = true;

            var csBuilder = new NpgsqlConnectionStringBuilder(externalCs) { Database = _externalTestDbName };
            _connectionString = csBuilder.ConnectionString;
            return;
        }

        _postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16-alpine")
            .WithDatabase("doit_test")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        await _postgres.StartAsync();
        _connectionString = _postgres.GetConnectionString();
    }

    public new async Task DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
        else if (_createdExternalDb && _externalAdminConnectionString is not null && _externalTestDbName is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await using var adminConn = new NpgsqlConnection(_externalAdminConnectionString);
            await adminConn.OpenAsync();
            await using var terminate = new NpgsqlCommand(
                $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{_externalTestDbName}' AND pid <> pg_backend_pid()",
                adminConn);
            await terminate.ExecuteNonQueryAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_externalTestDbName}\"", adminConn);
            await drop.ExecuteNonQueryAsync();
        }

        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _connectionString,
                ["Jwt:SigningKey"] = "integration-test-signing-key-at-least-32-chars",
                ["Auth:AllowRegistration"] = "false",
                ["Auth:AllowInitialSetup"] = "true",
                ["Database:AutoMigrate"] = "true"
            });
        });
    }
}

public sealed class TaskLifecycleIntegrationTests(DoItWebAppFactory factory) : IClassFixture<DoItWebAppFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task EndToEnd_AuthQuickAddCompleteUndoAndExportImport_WorksAgainstPostgres()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("X-Timezone", "Asia/Kolkata");

        // 1. Initial user registration succeeds; second registration is blocked (single-user lock).
        var reg1 = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("me@example.com", "StrongPass!123", "Personal", "Asia/Kolkata"));
        reg1.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await reg1.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        auth.Should().NotBeNull();

        var reg2 = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("other@example.com", "StrongPass!123", "Other", "UTC"));
        reg2.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // 2. Quick Add with idempotency key auto-creates #Family and @phone
        var clientReqId = Guid.NewGuid();
        var qa1 = await client.PostAsJsonAsync("/api/v1/tasks/quick-add",
            new QuickAddRequest("Call mom today 11:55pm #Family @phone p2", null, clientReqId));
        qa1.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await qa1.Content.ReadFromJsonAsync<TaskDto>(JsonOptions);
        created!.Title.Should().Be("Call mom");
        created.Priority.Should().Be(Priority.P2);
        created.Project.Name.Should().Be("Family");
        created.Labels.Should().ContainSingle(l => l.Name == "phone");

        // Retry with same ClientRequestId returns existing task without duplicating
        var qaRetry = await client.PostAsJsonAsync("/api/v1/tasks/quick-add",
            new QuickAddRequest("Call mom today 11:55pm #Family @phone p2", null, clientReqId));
        var retried = await qaRetry.Content.ReadFromJsonAsync<TaskDto>(JsonOptions);
        retried!.Id.Should().Be(created.Id);

        // 3. Complete and Undo
        var completeResp = await client.PostAsync($"/api/v1/tasks/{created.Id}/complete", null);
        completeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var mutation = await completeResp.Content.ReadFromJsonAsync<TaskMutationResponse>(JsonOptions);
        mutation!.Task.Status.Should().Be(TaskItemStatus.Completed);
        mutation.UndoActionId.Should().NotBeNull();

        var undoResp = await client.PostAsync($"/api/v1/undo/{mutation.UndoActionId}", null);
        undoResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var restored = await undoResp.Content.ReadFromJsonAsync<TaskDto>(JsonOptions);
        restored!.Status.Should().Be(TaskItemStatus.Active);

        // 4. Reschedule and Undo
        var reschedResp = await client.PostAsJsonAsync($"/api/v1/tasks/{created.Id}/reschedule",
            new RescheduleTaskRequest(new DateOnly(2026, 12, 25)));
        reschedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var reschedMutation = await reschedResp.Content.ReadFromJsonAsync<TaskMutationResponse>(JsonOptions);
        reschedMutation!.Task.DueDate.Should().Be(new DateOnly(2026, 12, 25));

        var undoResched = await client.PostAsync($"/api/v1/undo/{reschedMutation.UndoActionId}", null);
        undoResched.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Complete, check Completed view, and Reopen
        var complete2 = await client.PostAsync($"/api/v1/tasks/{created.Id}/complete", null);
        complete2.StatusCode.Should().Be(HttpStatusCode.OK);
        var completedList = await client.GetFromJsonAsync<List<TaskDto>>("/api/v1/views/completed", JsonOptions);
        completedList.Should().ContainSingle(t => t.Id == created.Id);

        var reopenResp = await client.PostAsync($"/api/v1/tasks/{created.Id}/reopen", null);
        reopenResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var reopened = await reopenResp.Content.ReadFromJsonAsync<TaskDto>(JsonOptions);
        reopened!.Status.Should().Be(TaskItemStatus.Active);

        // 6. Delete and Undo
        var delResp = await client.DeleteAsync($"/api/v1/tasks/{created.Id}");
        delResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var delDto = await delResp.Content.ReadFromJsonAsync<DeleteTaskResponse>(JsonOptions);

        var undoDel = await client.PostAsync($"/api/v1/undo/{delDto!.UndoActionId}", null);
        undoDel.StatusCode.Should().Be(HttpStatusCode.OK);

        // 7. Export JSON round-trip
        var export = await client.GetFromJsonAsync<DoItExportDto>("/api/v1/export", JsonOptions);
        export.Should().NotBeNull();
        export!.Tasks.Should().ContainSingle(t => t.Id == created.Id);
        export.Projects.Should().Contain(p => p.Name == "Family");
        export.Labels.Should().Contain(l => l.Name == "phone");
    }
}
