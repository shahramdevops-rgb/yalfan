namespace Yalfan.Domain.Identity;

/// <summary>
/// What a person may do. Each user has exactly one role; finer permissions sit on top of the role
/// later. The store's customers have none: they are no users (ADR 0099).
/// </summary>
public enum Role
{
    /// <summary>The workshop owner: everything, including managing staff users.</summary>
    Owner,

    /// <summary>The workshop manager.</summary>
    Manager,

    /// <summary>The office operator who enters the daily work.</summary>
    Operator,

    /// <summary>
    /// An outside contractor. He logs in to the workers' and contractors' app, never to the panel,
    /// with the mobile on his profile; his account is linked to that profile (ADR 0046).
    /// </summary>
    Contractor,
}
