using DoIt.Application.Abstractions;
using DoIt.Infrastructure.Persistence;
using DoIt.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DoIt.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(jwtOptions);

        var normalizedConnectionString = PostgresConnectionStringHelper.Normalize(connectionString);

        services.AddDbContext<DoItDbContext>(options =>
            options.UseNpgsql(normalizedConnectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(DoItDbContext).Assembly.FullName);
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
            }));

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<ILabelRepository, LabelRepository>();
        services.AddScoped<ITaskRepository, TaskRepository>();
        services.AddScoped<IUndoActionRepository, UndoActionRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

        services.AddSingleton<IPasswordHasherService, PasswordHasherService>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        return services;
    }
}
