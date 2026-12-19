using System.Text.Json;
using Peyhum.Ap.Core;
using Peyhum.Ap.Processing;

namespace Peyhum.Ap.Cli;

/// <summary>
/// Reads every sample PDF, compares the result field by field with its answer key, and checks the
/// pipeline reaches the expected decision. Each run makes one Claude call per sample.
/// </summary>
internal static class Evaluation
{
    public static async Task<int> RunAsync(string folder, IInvoiceExtractor extractor, InvoicePipeline pipeline)
    {
        var pdfs = Directory.GetFiles(folder, "*.pdf").Order().ToList();
        if (pdfs.Count == 0)
        {
            Console.Error.WriteLine($"No PDFs in {folder}. Run `ap samples {folder}` first.");
            return 1;
        }

        int fieldsRight = 0, fieldsTotal = 0, decisionsRight = 0;
        foreach (var pdf in pdfs)
        {
            var keyPath = Path.ChangeExtension(pdf, ".expected.json");
            var key = JsonSerializer.Deserialize<SampleAnswer>(File.ReadAllText(keyPath), JsonMasterData.SerializerOptions)!;

            var actual = await extractor.ExtractAsync(File.ReadAllBytes(pdf), "application/pdf");
            var misses = Compare(key.Invoice, actual);
            var fields = FieldCount(key.Invoice);
            fieldsTotal += fields;
            fieldsRight += fields - misses.Count;

            var decision = pipeline.Process(actual).Decision.Outcome;
            var decisionOk = decision == key.ExpectedOutcome;
            if (decisionOk) decisionsRight++;

            var name = Path.GetFileNameWithoutExtension(pdf);
            Console.WriteLine($"{(misses.Count == 0 && decisionOk ? "PASS" : "MISS")}  {name,-34} fields {fields - misses.Count}/{fields}  decision {decision}{(decisionOk ? "" : $" (expected {key.ExpectedOutcome})")}");
            foreach (var miss in misses) Console.WriteLine($"      {miss}");
        }

        Console.WriteLine();
        Console.WriteLine($"Field accuracy:    {fieldsRight}/{fieldsTotal} ({100.0 * fieldsRight / fieldsTotal:0.0}%)");
        Console.WriteLine($"Correct decisions: {decisionsRight}/{pdfs.Count} ({100.0 * decisionsRight / pdfs.Count:0.0}%)");
        return decisionsRight == pdfs.Count ? 0 : 3;
    }

    private static int FieldCount(Invoice i) => 8 + i.Lines.Count * 4 + i.Taxes.Count * 3;

    private static List<string> Compare(Invoice expected, Invoice actual)
    {
        var misses = new List<string>();
        void Check(string field, object? want, object? got)
        {
            if (!Equals(Canon(want), Canon(got))) misses.Add($"{field}: expected '{want}', got '{got}'");
        }

        Check("vendor_name", expected.VendorName, actual.VendorName);
        Check("vendor_gst_hst_number", expected.VendorTaxNumber, actual.VendorTaxNumber);
        Check("invoice_number", expected.InvoiceNumber, actual.InvoiceNumber);
        Check("invoice_date", expected.InvoiceDate, actual.InvoiceDate);
        Check("purchase_order_number", expected.PurchaseOrderNumber, actual.PurchaseOrderNumber);
        Check("currency", expected.Currency, actual.Currency);
        Check("subtotal", expected.Subtotal, actual.Subtotal);
        Check("total", expected.Total, actual.Total);

        for (var i = 0; i < expected.Lines.Count; i++)
        {
            var e = expected.Lines[i];
            var a = i < actual.Lines.Count ? actual.Lines[i] : null;
            Check($"lines[{i}].description", e.Description, a?.Description);
            Check($"lines[{i}].quantity", e.Quantity, a?.Quantity);
            Check($"lines[{i}].unit_price", e.UnitPrice, a?.UnitPrice);
            Check($"lines[{i}].amount", e.Amount, a?.Amount);
        }

        for (var i = 0; i < expected.Taxes.Count; i++)
        {
            var e = expected.Taxes[i];
            var a = actual.Taxes.FirstOrDefault(t => t.Kind == e.Kind);
            Check($"taxes[{e.Kind}].kind", e.Kind, a?.Kind);
            Check($"taxes[{e.Kind}].rate_percent", e.RatePercent, a?.RatePercent);
            Check($"taxes[{e.Kind}].amount", e.Amount, a?.Amount);
        }

        return misses;
    }

    // Compare without caring about case, spacing or trailing zeros.
    private static object? Canon(object? value) => value switch
    {
        null => null,
        string s when string.IsNullOrWhiteSpace(s) => null,
        string s => Normalize.Reference(s),
        decimal d => d / 1.0000000000000000000000000000m,
        _ => value,
    };
}

internal sealed record SampleAnswer(Invoice Invoice, ApprovalOutcome ExpectedOutcome, string Scenario);
