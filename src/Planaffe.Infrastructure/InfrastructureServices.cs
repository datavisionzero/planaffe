using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Planaffe.Application.Ports;
using Planaffe.Infrastructure.Email;
using Planaffe.Infrastructure.Security;
using Planaffe.Infrastructure.Persistence;

namespace Planaffe.Infrastructure;

/// <summary>
/// What this layer offers the composition root.
/// </summary>
public static class InfrastructureServices
{
    /// <summary>
    /// The connection string's name in configuration — as an environment
    /// variable, <c>ConnectionStrings__Postgres</c>.
    /// </summary>
    public const string ConnectionStringName = "Postgres";

    public static IServiceCollection AddPlanaffeInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Read when the context is first built rather than when it is
        // registered: registering must stay free of side effects, because the
        // OpenAPI tooling builds the host at compile time and has no database.
        services.AddDbContext<PlanaffeDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"ConnectionStrings:{ConnectionStringName} is not configured.")));

        services.AddSingleton<IChanges>(provider => new PostgresChanges(
            configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"ConnectionStrings:{ConnectionStringName} is not configured."),
            provider.GetRequiredService<ILogger<PostgresChanges>>()));

        services.AddScoped<SchemaMigrator>();

        services.AddScoped<IInstanceTitle, InstanceTitle>();
        services.AddScoped<IIdentities, Identities>();
        services.AddScoped<ITokens, Tokens>();
        services.AddScoped<IMcpClients, McpClients>();
        services.AddScoped<IWorkspaces, Workspaces>();
        services.AddScoped<IProjects, Projects>();
        services.AddScoped<IProjectAccess, ProjectAccesses>();
        services.AddScoped<ILabels, Labels>();
        services.AddScoped<ICycles, Cycles>();
        services.AddScoped<IEpics, Epics>();
        services.AddScoped<ISpaces, Spaces>();
        services.AddScoped<ISpaceAccess, SpaceAccesses>();
        services.AddScoped<IPages, Pages>();
        services.AddScoped<IIssues, Issues>();
        services.AddScoped<IGitLab, GitLabStore>();
        services.AddScoped<IInbox, Inbox>();
        services.AddScoped<IRunners, Runners>();
        services.AddScoped<IReleases, Releases>();
        services.AddScoped<IHistory, History>();
        services.AddScoped<ITransactions, Transactions>();
        services.AddScoped<IIdempotency, Idempotency>();
        services.AddScoped<IOneTimeSecrets, OneTimeSecrets>();
        services.AddScoped<IBrowserSessions, BrowserSessions>();
        services.AddScoped<IDeviceLogins, DeviceLogins>();
        services.AddScoped<IMcpGrants, McpGrants>();
        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
        services.AddTransient<IEmailSender, SmtpEmailSender>();

        return services;
    }
}
