using Peyhum.Ap.Core;

namespace Peyhum.Ap.Validation;

/// <summary>What the checks know about the invoice besides the invoice itself.</summary>
public sealed record ValidationContext(IMasterData MasterData, Vendor? Vendor, PurchaseOrder? PurchaseOrder);

/// <summary>One check. Return nothing when the invoice passes.</summary>
public interface IInvoiceRule
{
    IEnumerable<Finding> Check(Invoice invoice, ValidationContext context);
}

public sealed record ValidationResult(Vendor? Vendor, PurchaseOrder? PurchaseOrder, IReadOnlyList<Finding> Findings);

/// <summary>Finds the vendor and PO, then runs every rule.</summary>
public sealed class InvoiceValidator(IMasterData masterData, IEnumerable<IInvoiceRule> rules)
{
    /// <summary>The standard rule set: arithmetic, Canadian sales tax, vendor, duplicates and PO match.</summary>
    public static InvoiceValidator Default(IMasterData masterData, MatchTolerances? tolerances = null)
    {
        var t = tolerances ?? new MatchTolerances();
        return new InvoiceValidator(masterData,
        [
            new ArithmeticRule(t),
            new CanadianTaxRule(t),
            new VendorRule(),
            new DuplicateRule(),
            new PurchaseOrderMatchRule(t),
        ]);
    }

    public ValidationResult Validate(Invoice invoice)
    {
        var vendor = VendorMatcher.Find(invoice, masterData.Vendors);
        var po = invoice.PurchaseOrderNumber is { Length: > 0 } number ? masterData.FindPurchaseOrder(number) : null;
        var context = new ValidationContext(masterData, vendor, po);

        var findings = rules.SelectMany(r => r.Check(invoice, context)).ToList();

        foreach (var field in invoice.LowConfidenceFields)
        {
            findings.Add(new Finding("extraction.low_confidence", Severity.Warning,
                $"The extractor wasn't sure about '{field}'. Check it against the document."));
        }

        return new ValidationResult(vendor, po, findings);
    }
}

/// <summary>How far amounts can be off before a check fails.</summary>
public sealed record MatchTolerances
{
    /// <summary>Rounding allowance on totals and tax, in dollars.</summary>
    public decimal RoundingAmount { get; init; } = 0.02m;

    /// <summary>How much an invoice unit price can differ from the PO price, as a percentage.</summary>
    public decimal PriceVariancePercent { get; init; } = 2m;
}
