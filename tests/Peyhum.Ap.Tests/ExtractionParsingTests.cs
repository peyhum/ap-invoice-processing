using System.Text.Json;
using Peyhum.Ap.Core;
using Peyhum.Ap.Extraction;

namespace Peyhum.Ap.Tests;

public class ExtractionParsingTests
{
    [Fact]
    public void Structured_output_json_maps_onto_an_invoice()
    {
        const string json = """
        {
          "vendor_name": "Distributions Mont-Royal Inc.",
          "vendor_gst_hst_number": "834567893RT0001",
          "vendor_qst_number": "1234567890TQ0001",
          "invoice_number": "F-2026-1187",
          "invoice_date": "2026-12-04",
          "due_date": null,
          "purchase_order_number": null,
          "bill_to_location": "Montreal - Plateau",
          "currency": "CAD",
          "lines": [ { "sku": "MR-DEG", "description": "Nettoyant dégraissant 4 L", "quantity": 12, "unit_price": 21.5, "amount": 258.0 } ],
          "taxes": [ { "kind": "gst", "rate_percent": 5, "amount": 12.9 }, { "kind": "qst", "rate_percent": 9.975, "amount": 25.74 } ],
          "subtotal": 258.0,
          "total": 296.64,
          "low_confidence_fields": ["bill_to_location"]
        }
        """;

        var invoice = InvoiceSchema.Parse(json);

        Assert.Equal("F-2026-1187", invoice.InvoiceNumber);
        Assert.Equal(new DateOnly(2026, 12, 4), invoice.InvoiceDate);
        Assert.Null(invoice.DueDate);
        Assert.Equal(TaxKind.Qst, invoice.Taxes[1].Kind);
        Assert.Equal(9.975m, invoice.Taxes[1].RatePercent);
        Assert.Equal(21.5m, Assert.Single(invoice.Lines).UnitPrice);
        Assert.Equal(["bill_to_location"], invoice.LowConfidenceFields);
    }

    [Fact]
    public void Schema_requires_every_property_it_declares()
    {
        // Structured outputs needs every property listed in "required" and no extra properties allowed.
        var schema = JsonDocument.Parse(InvoiceSchema.Json).RootElement;
        AssertStrict(schema);
        AssertStrict(schema.GetProperty("properties").GetProperty("lines").GetProperty("items"));
        AssertStrict(schema.GetProperty("properties").GetProperty("taxes").GetProperty("items"));
    }

    private static void AssertStrict(JsonElement objectSchema)
    {
        Assert.False(objectSchema.GetProperty("additionalProperties").GetBoolean());
        var declared = objectSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order();
        var required = objectSchema.GetProperty("required").EnumerateArray().Select(e => e.GetString()!).Order();
        Assert.Equal(declared, required);
    }
}
