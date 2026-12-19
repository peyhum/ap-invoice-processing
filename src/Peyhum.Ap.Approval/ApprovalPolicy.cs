using System.Text.Json;
using Peyhum.Ap.Core;

namespace Peyhum.Ap.Approval;

/// <summary>
/// Who approves what. Kept in approval-policy.json so finance can change limits without a code change.
/// </summary>
public sealed record ApprovalPolicy
{
    /// <summary>A clean invoice matched to a PO is approved automatically up to this total.</summary>
    public decimal AutoApproveLimit { get; init; } = 2_500m;

    /// <summary>Approval tiers by invoice total, lowest first. The first tier the total fits in applies.</summary>
    public IReadOnlyList<ApprovalTier> Tiers { get; init; } =
    [
        new() { UpTo = 5_000m, Role = "location-manager" },
        new() { UpTo = 25_000m, Role = "regional-manager" },
        new() { UpTo = null, Role = "controller" },
    ];

    /// <summary>Per-location overrides of the tiers, keyed by location name.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ApprovalTier>> LocationTiers { get; init; } =
        new Dictionary<string, IReadOnlyList<ApprovalTier>>();

    public static ApprovalPolicy Load(string path) =>
        File.Exists(path)
            ? JsonSerializer.Deserialize<ApprovalPolicy>(File.ReadAllText(path), JsonMasterData.SerializerOptions) ?? new()
            : new();
}

public sealed record ApprovalTier
{
    /// <summary>Highest total this tier covers; null means no limit.</summary>
    public decimal? UpTo { get; init; }

    public required string Role { get; init; }
}

/// <summary>Turns the check results into a decision: auto-approve, route to a person, or block.</summary>
public sealed class ApprovalRouter(ApprovalPolicy policy)
{
    public ApprovalDecision Decide(Invoice invoice, PurchaseOrder? po, IReadOnlyList<Finding> findings)
    {
        var errors = findings.Where(f => f.Severity == Severity.Error).ToList();
        if (errors.Count > 0)
        {
            return new ApprovalDecision(ApprovalOutcome.Blocked, null,
                $"{Plural(errors.Count, "problem")} to fix first: {string.Join("; ", errors.Select(e => e.Code))}.");
        }

        var warnings = findings.Count(f => f.Severity == Severity.Warning);
        if (warnings == 0 && po is not null && invoice.Total <= policy.AutoApproveLimit)
        {
            return new ApprovalDecision(ApprovalOutcome.AutoApproved, null,
                $"Matched to PO {po.Number} with no exceptions, and {invoice.Total:N2} is within the auto-approve limit of {policy.AutoApproveLimit:N2}.");
        }

        var tiers = invoice.BillToLocation is { } location && policy.LocationTiers.TryGetValue(location, out var forLocation)
            ? forLocation
            : policy.Tiers;
        var tier = tiers.FirstOrDefault(t => t.UpTo is null || invoice.Total <= t.UpTo) ?? tiers[^1];

        var why = warnings > 0
            ? $"{Plural(warnings, "warning")} to review"
            : po is null ? "no PO to match against" : $"over the auto-approve limit of {policy.AutoApproveLimit:N2}";
        return new ApprovalDecision(ApprovalOutcome.NeedsApproval, tier.Role,
            $"Needs a {tier.Role} to approve {invoice.Total:N2}: {why}.");
    }

    private static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";
}
