using System.Globalization;
using Peyhum.Ap.Core;
using Peyhum.Ap.Web.Components.UI;

namespace Peyhum.Ap.Web.Services;

/// <summary>How invoices, findings and decisions are worded and coloured on screen.</summary>
public static class Display
{
    private static readonly CultureInfo Canada = CultureInfo.GetCultureInfo("en-CA");

    public static string Money(decimal amount, string currency = "CAD") =>
        currency == "CAD" ? amount.ToString("C2", Canada) : $"{amount.ToString("N2", Canada)} {currency}";

    public static string Date(DateOnly date) => date.ToString("MMM d, yyyy", Canada);

    public static string Date(DateTimeOffset when) => when.ToLocalTime().ToString("MMM d, h:mm tt", Canada);

    /// <summary>"location-manager" → "Location manager".</summary>
    public static string Role(string? role) =>
        string.IsNullOrEmpty(role) ? "" : char.ToUpperInvariant(role[0]) + role[1..].Replace('-', ' ');

    /// <summary>The status a person sees: what the pipeline decided, unless someone has since reviewed it.</summary>
    public static (string Label, Tone Tone, string Icon) Status(InvoiceRecord record) => record.Status switch
    {
        ReviewStatus.Approved => ("Approved", Components.UI.Tone.Good, "circle-check"),
        ReviewStatus.Rejected => ("Rejected", Components.UI.Tone.Neutral, "ban"),
        _ => record.Result.Decision.Outcome switch
        {
            ApprovalOutcome.AutoApproved => ("Auto-approved", Components.UI.Tone.Good, "circle-check"),
            ApprovalOutcome.NeedsApproval => ("Needs approval", Components.UI.Tone.Caution, "user-check"),
            _ => ("Blocked", Components.UI.Tone.Bad, "circle-alert"),
        },
    };

    public static Tone Tone(Severity severity) => severity switch
    {
        Severity.Error => Components.UI.Tone.Bad,
        Severity.Warning => Components.UI.Tone.Caution,
        _ => Components.UI.Tone.Neutral,
    };

    public static string Label(Severity severity) => severity switch
    {
        Severity.Error => "Error",
        Severity.Warning => "Warning",
        _ => "Note",
    };

    public static string Label(TaxKind kind) => kind switch
    {
        TaxKind.Gst => "GST",
        TaxKind.Hst => "HST",
        TaxKind.Qst => "QST",
        TaxKind.Pst => "PST",
        _ => "Tax",
    };

    public static string Plural(int count, string word) => count == 1 ? $"1 {word}" : $"{count} {word}s";
}
