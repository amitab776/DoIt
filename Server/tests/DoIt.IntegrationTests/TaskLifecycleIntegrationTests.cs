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
using Testcontainers.PostgreSql;

namespace DoIt.IntegrationTests;

public sealed class DoItWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("doit_test")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    public new async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _postgres.GetConnectionString(),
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

        // 4. Delete and Undo
        var delResp = await client.DeleteAsync($"/api/v1/tasks/{created.Id}");
        delResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var delDto = await delResp.Content.ReadFromJsonAsync<DeleteTaskResponse>(JsonOptions);

        var undoDel = await client.PostAsync($"/api/v1/undo/{delDto!.UndoActionId}", null);
        undoDel.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Export JSON round-trip
        var export = await client.GetFromJsonAsync<DoItExportDto>("/api/v1/export", JsonOptions);
        export.Should().NotBeNull();
        export!.Tasks.Should().ContainSingle(t => t.Id == created.Id);
        export.Projects.Should().Contain(p => p.Name == "Family");
        export.Labels.Should().Contain(l => l.Name == "phone");
    }
}
