using DoIt.Application.Services;
using DoIt.Domain.Parsing;
using DoIt.Domain.Recurrence;
using Microsoft.Extensions.DependencyInjection;

namespace DoIt.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services,
        Func<IServiceProvider, AuthOptions>? resolveAuthOptions = null)
    {
        services.AddSingleton(sp => resolveAuthOptions?.Invoke(sp) ?? new AuthOptions());

        // Strategy implementations for Recurrence
        services.AddSingleton<IRecurrenceStrategy, DailyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceStrategy, WeeklyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceStrategy, MonthlyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceStrategy, YearlyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceCalculator, RecurrenceCalculator>();

        // Strategy implementations for Natural-Language Parser
        services.AddSingleton<ITokenExtractor, PriorityExtractor>();
        services.AddSingleton<ITokenExtractor, ProjectExtractor>();
        services.AddSingleton<ITokenExtractor, LabelExtractor>();
        services.AddSingleton<ITokenExtractor, RecurrenceExtractor>();
        services.AddSingleton<ITokenExtractor, DateTimeExtractor>();
        services.AddSingleton<ITaskInputParser, TaskInputParser>();

        // Use-case services
        services.AddScoped<AuthService>();
        services.AddScoped<TaskService>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<ExportImportService>();

        return services;
    }
}
