namespace Peyhum.Ap.Core;

public enum Severity
{
    /// <summary>Worth knowing; doesn't stop the invoice.</summary>
    Info,

    /// <summary>A person should look before it's approved.</summary>
    Warning,

    /// <summary>The invoice can't be posted until this is fixed.</summary>
    Error,
}

/// <summary>One result from a check, e.g. "the PO price is 4% lower than the invoice".</summary>
public sealed record Finding(string Code, Severity Severity, string Message);

public enum ApprovalOutcome
{
    /// <summary>Clean, matched and under the auto-approve limit.</summary>
    AutoApproved,

    /// <summary>Needs a person with the given role to approve.</summary>
    NeedsApproval,

    /// <summary>Has errors; goes to the AP exception queue.</summary>
    Blocked,
}

public sealed record ApprovalDecision(ApprovalOutcome Outcome, string? ApproverRole, string Reason);

/// <summary>Everything the pipeline knows about one invoice after it's run.</summary>
public sealed record ProcessedInvoice
{
    public required Invoice Invoice { get; init; }
    public Vendor? Vendor { get; init; }
    public PurchaseOrder? PurchaseOrder { get; init; }
    public IReadOnlyList<Finding> Findings { get; init; } = [];
    public required ApprovalDecision Decision { get; init; }
}
