using Peyhum.Ap.Core;
using Peyhum.Ap.Validation;

namespace Peyhum.Ap.Tests;

public class ValidationTests
{
    private static IReadOnlyList<Finding> Check(Invoice invoice, params PostedInvoice[] posted) =>
        InvoiceValidator.Default(TestData.MasterData(posted)).Validate(invoice).Findings;

    private static IEnumerable<string> Codes(IReadOnlyList<Finding> findings) => findings.Select(f => f.Code);

    [Fact]
    public void Clean_invoice_has_no_findings()
    {
        Assert.Empty(Check(TestData.CleanInvoice()));
    }

    [Fact]
    public void Line_that_does_not_multiply_out_is_an_error()
    {
        var invoice = TestData.CleanInvoice() with
        {
            Lines = [new() { Sku = "TOM", Description = "Roma tomatoes", Quantity = 10, UnitPrice = 40m, Amount = 410m }],
            Subtotal = 410m,
            Total = 410m,
        };

        var finding = Assert.Single(Check(invoice), f => f.Code == "math.line");
        Assert.Equal(Severity.Error, finding.Severity);
    }

    [Fact]
    public void Total_that_does_not_add_up_is_an_error()
    {
        Assert.Contains("math.total", Codes(Check(TestData.CleanInvoice() with { Total = 401m })));
    }

    [Fact]
    public void Wrong_hst_amount_is_an_error()
    {
        Assert.Contains("tax.amount", Codes(Check(TestData.HstInvoice(100m, hst: 15m))));
    }

    [Fact]
    public void Unusual_tax_rate_is_a_warning()
    {
        var invoice = TestData.HstInvoice() with { Taxes = [new() { Kind = TaxKind.Hst, RatePercent = 12m, Amount = 12m }], Total = 112m };
        Assert.Contains(Check(invoice), f => f is { Code: "tax.rate", Severity: Severity.Warning });
    }

    [Fact]
    public void Hst_without_a_gst_number_is_an_error()
    {
        Assert.Contains("tax.gst_number_missing", Codes(Check(TestData.HstInvoice() with { VendorTaxNumber = null })));
    }

    [Fact]
    public void Qst_is_charged_on_the_subtotal_and_needs_a_qst_number()
    {
        var invoice = TestData.HstInvoice() with
        {
            Taxes = [new() { Kind = TaxKind.Gst, RatePercent = 5m, Amount = 5m }, new() { Kind = TaxKind.Qst, RatePercent = 9.975m, Amount = 9.98m }],
            Total = 114.98m,
        };

        var codes = Codes(Check(invoice)).ToList();
        Assert.DoesNotContain("tax.amount", codes);
        Assert.Contains("tax.qst_number_missing", codes);
    }

    [Fact]
    public void Unknown_vendor_is_an_error()
    {
        Assert.Contains("vendor.unknown", Codes(Check(TestData.CleanInvoice() with { VendorName = "Someone Else Ltd", VendorTaxNumber = null })));
    }

    [Fact]
    public void Vendor_is_matched_by_name_without_suffixes_or_punctuation()
    {
        var invoice = TestData.CleanInvoice() with { VendorName = "LAKESHORE PRODUCE CO", VendorTaxNumber = null };
        Assert.DoesNotContain("vendor.unknown", Codes(Check(invoice)));
    }

    [Fact]
    public void Different_tax_number_from_the_one_on_file_is_a_warning()
    {
        var invoice = TestData.CleanInvoice() with { VendorTaxNumber = "812345671RT0009" };
        Assert.Contains(Check(invoice), f => f is { Code: "vendor.tax_number_mismatch", Severity: Severity.Warning });
    }

    [Fact]
    public void Same_invoice_number_already_posted_is_an_error_even_with_different_formatting()
    {
        var posted = new PostedInvoice { VendorId = "V1", InvoiceNumber = "inv 0001", InvoiceDate = new(2026, 11, 1), Total = 99m };
        Assert.Contains("duplicate.number", Codes(Check(TestData.CleanInvoice(), posted)));
    }

    [Fact]
    public void Same_total_within_a_week_is_a_possible_duplicate()
    {
        var posted = new PostedInvoice { VendorId = "V1", InvoiceNumber = "INV-0", InvoiceDate = new(2026, 11, 27), Total = 400m };
        Assert.Contains(Check(TestData.CleanInvoice(), posted), f => f is { Code: "duplicate.possible", Severity: Severity.Warning });
    }

    [Fact]
    public void Vendor_that_requires_a_po_must_quote_one()
    {
        Assert.Contains("po.missing", Codes(Check(TestData.CleanInvoice() with { PurchaseOrderNumber = null })));
    }

    [Fact]
    public void Unknown_po_is_an_error()
    {
        Assert.Contains("po.not_found", Codes(Check(TestData.CleanInvoice() with { PurchaseOrderNumber = "PO-999" })));
    }

    [Fact]
    public void Price_above_po_beyond_tolerance_is_a_warning()
    {
        var invoice = TestData.CleanInvoice() with
        {
            Lines = [new() { Sku = "TOM", Description = "Roma tomatoes", Quantity = 10, UnitPrice = 42m, Amount = 420m }],
            Subtotal = 420m,
            Total = 420m,
        };

        Assert.Contains(Check(invoice), f => f is { Code: "po.price_variance", Severity: Severity.Warning });
    }

    [Fact]
    public void Price_within_tolerance_passes()
    {
        var invoice = TestData.CleanInvoice() with
        {
            Lines = [new() { Sku = "TOM", Description = "Roma tomatoes", Quantity = 10, UnitPrice = 40.50m, Amount = 405m }],
            Subtotal = 405m,
            Total = 405m,
        };

        Assert.Empty(Check(invoice));
    }

    [Fact]
    public void Invoicing_more_than_was_received_is_a_warning()
    {
        var invoice = TestData.CleanInvoice() with
        {
            Lines = [new() { Sku = "ONI", Description = "Onions", Quantity = 5, UnitPrice = 30m, Amount = 150m }],
            Subtotal = 150m,
            Total = 150m,
        };

        Assert.Contains("po.not_received", Codes(Check(invoice)));
    }

    [Fact]
    public void Low_confidence_fields_become_warnings()
    {
        var invoice = TestData.CleanInvoice() with { LowConfidenceFields = ["invoice_date"] };
        Assert.Contains(Check(invoice), f => f is { Code: "extraction.low_confidence", Severity: Severity.Warning });
    }
}
