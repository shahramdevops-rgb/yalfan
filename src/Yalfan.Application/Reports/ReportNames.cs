namespace Yalfan.Application.Reports;

/// <summary>
/// A contractor as a report names him, with his active flag (ADR 0022): a switched-off contractor
/// is listed too, because what he is owed and the pieces he still has are real (ADR 0043).
/// </summary>
public sealed record ReportContractor(Guid Id, string FullName, bool IsActive);

/// <summary>The model a work order sews, as the panel names it: «کوله ۱۲».</summary>
public sealed record ReportModel(Guid Id, int Number, string Name);

/// <summary>The part of the model a work order sews (ADR 0033).</summary>
public sealed record ReportPart(Guid Id, string Name);
