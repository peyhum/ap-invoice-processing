using System.Text.RegularExpressions;
using Peyhum.Ap.Core;

namespace Peyhum.Ap.Validation;

/// <summary>Lines add up to the subtotal, and subtotal plus tax adds up to the total.</summary>
public sealed class ArithmeticRule(MatchTolerances tolerances) : IInvoiceRule
{
    public IEnumerable<Finding> Check(Invoice invoice, ValidationContext context)
    {
        var tol = tolerances.RoundingAmount;

        foreach (var (line, i) in invoice.Lines.Select((l, i) => (l, i + 1)))
        {
            var expected = Math.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero);
            if (Math.Abs(expected - line.Amount) > tol)
            {
                yield return new Finding("math.line", Severity.Error,
                    $"Line {i} ({line.Description}): {line.Quantity} × {line.UnitPrice:0.00} = {expected:0.00}, but the invoice says {line.Amount:0.00}.");
            }
        }

        if (invoice.Lines.Count > 0)
        {
            var lineSum = invoice.Lines.Sum(l => l.Amount);
            if (Math.Abs(lineSum - invoice.Subtotal) > tol)
            {
                yield return new Finding("math.subtotal", Severity.Error,
                    $"Lines add up to {lineSum:0.00}, but the subtotal is {invoice.Subtotal:0.00}.");
            }
        }

        var expectedTotal = invoice.Subtotal + invoice.Taxes.Sum(t => t.Amount);
        if (Math.Abs(expectedTotal - invoice.Total) > tol)
        {
            yield return new Finding("math.total", Severity.Error,
                $"Subtotal plus tax is {expectedTotal:0.00}, but the total is {invoice.Total:0.00}.");
        }
    }
}

/// <summary>GST, HST, QST and PST use real rates, are calculated correctly, and come with a valid registration number.</summary>
public sealed partial class CanadianTaxRule(MatchTolerances tolerances) : IInvoiceRule
{
    // Rates in effect in 2026. HST: 13% ON, 14% NS, 15% NB/NL/PE.
    private static readonly Dictionary<TaxKind, decimal[]> KnownRates = new()
    {
        [TaxKind.Gst] = [5m],
        [TaxKind.Hst] = [13m, 14m, 15m],
        [TaxKind.Qst] = [9.975m],
        [TaxKind.Pst] = [6m, 7m],
    };

    [GeneratedRegex(@"^\d{9}RT\d{4}$")]
    private static partial Regex GstNumberPattern();

    [GeneratedRegex(@"^\d{10}TQ\d{4}$")]
    private static partial Regex QstNumberPattern();

    public IEnumerable<Finding> Check(Invoice invoice, ValidationContext context)
    {
        foreach (var tax in invoice.Taxes)
        {
            if (KnownRates.TryGetValue(tax.Kind, out var rates) && !rates.Contains(tax.RatePercent))
            {
                yield return new Finding("tax.rate", Severity.Warning,
                    $"{tax.Kind.ToString().ToUpperInvariant()} at {tax.RatePercent}% isn't a current Canadian rate.");
            }

            // Quebec QST is charged on the price before GST, so every rate applies to the subtotal.
            var expected = Math.Round(invoice.Subtotal * tax.RatePercent / 100m, 2, MidpointRounding.AwayFromZero);
            if (Math.Abs(expected - tax.Amount) > tolerances.RoundingAmount)
            {
                yield return new Finding("tax.amount", Severity.Error,
                    $"{tax.Kind.ToString().ToUpperInvariant()} at {tax.RatePercent}% of {invoice.Subtotal:0.00} is {expected:0.00}, but the invoice says {tax.Amount:0.00}.");
            }
        }

        var chargesGst = invoice.Taxes.Any(t => t.Kind is TaxKind.Gst or TaxKind.Hst);
        if (chargesGst)
        {
            if (invoice.VendorTaxNumber is not { Length: > 0 } gst)
            {
                yield return new Finding("tax.gst_number_missing", Severity.Error,
                    "The invoice charges GST/HST but shows no GST/HST registration number, so the tax can't be claimed as an input tax credit.");
            }
            else if (!GstNumberPattern().IsMatch(Normalize.TaxNumber(gst)))
            {
                yield return new Finding("tax.gst_number_format", Severity.Warning,
                    $"'{gst}' doesn't look like a GST/HST number (9 digits, RT, 4 digits).");
            }
        }

        if (invoice.Taxes.Any(t => t.Kind == TaxKind.Qst))
        {
            if (invoice.VendorQstNumber is not { Length: > 0 } qst)
            {
                yield return new Finding("tax.qst_number_missing", Severity.Error,
                    "The invoice charges QST but shows no QST registration number.");
            }
            else if (!QstNumberPattern().IsMatch(Normalize.TaxNumber(qst)))
            {
                yield return new Finding("tax.qst_number_format", Severity.Warning,
                    $"'{qst}' doesn't look like a QST number (10 digits, TQ, 4 digits).");
            }
        }
    }
}

/// <summary>The vendor is in the vendor master, and its tax number matches.</summary>
public sealed class VendorRule : IInvoiceRule
{
    public IEnumerable<Finding> Check(Invoice invoice, ValidationContext context)
    {
        if (context.Vendor is not { } vendor)
        {
            yield return new Finding("vendor.unknown", Severity.Error,
                $"'{invoice.VendorName}' isn't in the vendor master. Set up the vendor before this invoice can be paid.");
            yield break;
        }

        if (invoice.VendorTaxNumber is { Length: > 0 } onInvoice && vendor.TaxNumber is { Length: > 0 } onFile &&
            Normalize.TaxNumber(onInvoice) != Normalize.TaxNumber(onFile))
        {
            yield return new Finding("vendor.tax_number_mismatch", Severity.Warning,
                $"The invoice's GST/HST number {onInvoice} doesn't match the one on file for {vendor.Name} ({onFile}). This can be a sign of a fake invoice.");
        }
    }
}

/// <summary>The invoice hasn't been entered before.</summary>
public sealed class DuplicateRule : IInvoiceRule
{
    public IEnumerable<Finding> Check(Invoice invoice, ValidationContext context)
    {
        if (context.Vendor is not { } vendor) yield break;

        var posted = context.MasterData.PostedInvoicesFor(vendor.Id);
        var number = Normalize.Reference(invoice.InvoiceNumber);

        var exact = posted.FirstOrDefault(p => Normalize.Reference(p.InvoiceNumber) == number);
        if (exact is not null)
        {
            yield return new Finding("duplicate.number", Severity.Error,
                $"Invoice {exact.InvoiceNumber} from {vendor.Name} was already entered on {exact.InvoiceDate:yyyy-MM-dd} for {exact.Total:0.00}.");
            yield break;
        }

        var similar = posted.FirstOrDefault(p =>
            p.Total == invoice.Total && Math.Abs(p.InvoiceDate.DayNumber - invoice.InvoiceDate.DayNumber) <= 7);
        if (similar is not null)
        {
            yield return new Finding("duplicate.possible", Severity.Warning,
                $"{vendor.Name} has another invoice ({similar.InvoiceNumber}, {similar.InvoiceDate:yyyy-MM-dd}) for the same total within a week. It may be the same invoice with a new number.");
        }
    }
}

/// <summary>
/// Two-way match (invoice price against the PO) and three-way match (invoice quantity against goods received).
/// </summary>
public sealed class PurchaseOrderMatchRule(MatchTolerances tolerances) : IInvoiceRule
{
    public IEnumerable<Finding> Check(Invoice invoice, ValidationContext context)
    {
        if (invoice.PurchaseOrderNumber is not { Length: > 0 } number)
        {
            if (context.Vendor is { RequiresPurchaseOrder: true } v)
            {
                yield return new Finding("po.missing", Severity.Error,
                    $"{v.Name} requires a PO, and the invoice doesn't quote one.");
            }

            yield break;
        }

        if (context.PurchaseOrder is not { } po)
        {
            yield return new Finding("po.not_found", Severity.Error, $"PO {number} isn't an open purchase order.");
            yield break;
        }

        if (context.Vendor is { } vendor && po.VendorId != vendor.Id)
        {
            yield return new Finding("po.wrong_vendor", Severity.Error,
                $"PO {po.Number} was issued to another vendor ({po.VendorId}), not to {vendor.Name}");
        }

        foreach (var line in invoice.Lines)
        {
            var poLine = MatchLine(line, po);
            if (poLine is null)
            {
                yield return new Finding("po.line_not_on_po", Severity.Warning,
                    $"'{line.Description}' isn't on PO {po.Number}.");
                continue;
            }

            if (poLine.UnitPrice != 0)
            {
                var variance = (line.UnitPrice - poLine.UnitPrice) / poLine.UnitPrice * 100m;
                if (Math.Abs(variance) > tolerances.PriceVariancePercent)
                {
                    yield return new Finding("po.price_variance", variance > 0 ? Severity.Warning : Severity.Info,
                        $"'{line.Description}': invoiced at {line.UnitPrice:0.00}, PO price {poLine.UnitPrice:0.00} ({variance:+0.0;-0.0}%).");
                }
            }

            if (line.Quantity > poLine.QuantityReceived)
            {
                yield return new Finding("po.not_received", Severity.Warning,
                    $"'{line.Description}': invoiced for {line.Quantity}, but only {poLine.QuantityReceived} received so far.");
            }
        }
    }

    private static PurchaseOrderLine? MatchLine(InvoiceLine line, PurchaseOrder po)
    {
        if (line.Sku is { Length: > 0 } sku)
        {
            var key = Normalize.Reference(sku);
            var bySku = po.Lines.FirstOrDefault(l => l.Sku is not null && Normalize.Reference(l.Sku) == key);
            if (bySku is not null) return bySku;
        }

        var description = Normalize.CompanyName(line.Description);
        return po.Lines.FirstOrDefault(l => Normalize.CompanyName(l.Description) == description);
    }
}
