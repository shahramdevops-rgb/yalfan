using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Yalfan.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Name of the connection string that points at the PostgreSQL database.</summary>
    public const string ConnectionStringName = "Database";

    /// <summary>
    /// Apply pending migrations when the API starts. Off unless configuration turns it on, so
    /// that starting the API can never change a database schema by surprise; allowed only in
    /// Development and Testing (<see cref="DatabaseOptionsValidator"/>).
    /// </summary>
    public bool MigrateOnStartup { get; set; }
}

/// <summary>
/// Stops the start when migrations on start are asked for outside Development and Testing:
/// they would need the table owner's password, which the running API must not hold, because
/// the table owner can drop the audit's append-only trigger (ADR 0013). There the API's
/// <c>migrate</c> command runs them instead, as a step of its own (ADR 0008).
/// </summary>
internal sealed class DatabaseOptionsValidator(IHostEnvironment environment) : IValidateOptions<DatabaseOptions>
{
    public ValidateOptionsResult Validate(string? name, DatabaseOptions options) =>
        options.MigrateOnStartup && !environment.IsDevelopment() && !environment.IsEnvironment("Testing")
            ? ValidateOptionsResult.Fail(
                "Database:MigrateOnStartup is allowed only in Development and Testing. Elsewhere run the API's migrate command as the table owner; the running API connects as "
                + DatabaseRoles.Application + ".")
            : ValidateOptionsResult.Success;
}
