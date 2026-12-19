using System.Text.Json;
using System.Text.Json.Serialization;
using Peyhum.Ap.Core;

namespace Peyhum.Ap.Extraction;

/// <summary>The JSON shape Claude must return, and how it maps onto <see cref="Invoice"/>.</summary>
internal static class InvoiceSchema
{
    /// <summary>The instructions every model gets, whichever provider reads the invoice.</summary>
    public const string Instructions = """
        You are an accounts payable clerk at a Canadian multi-location business.
        Read the attached supplier invoice and fill in every field of the JSON schema.

        - Copy numbers, names and reference codes exactly as printed. Don't correct the supplier's arithmetic:
          if a line or total looks wrong, report what is printed. Later checks look for errors.
        - Dates as YYYY-MM-DD. Read day/month order from context (a French invoice dated 03/04/2026 is 3 April).
        - French invoices: TPS is GST, TVH is HST, TVQ is QST.
        - Use null for a field that isn't on the invoice; never guess a tax number or PO number.
        - List in low_confidence_fields any field you had to infer or couldn't read clearly.
        """;

    public const string Json = """
    {
      "type": "object",
      "additionalProperties": false,
      "required": ["vendor_name", "vendor_gst_hst_number", "vendor_qst_number", "invoice_number", "invoice_date",
                   "due_date", "purchase_order_number", "bill_to_location", "currency", "lines", "taxes",
                   "subtotal", "total", "low_confidence_fields"],
      "properties": {
        "vendor_name": { "type": "string", "description": "Legal or trading name of the supplier who issued the invoice." },
        "vendor_gst_hst_number": { "type": ["string", "null"], "description": "GST/HST registration number (9 digits + RT + 4 digits), as printed." },
        "vendor_qst_number": { "type": ["string", "null"], "description": "Quebec QST registration number (10 digits + TQ + 4 digits), as printed." },
        "invoice_number": { "type": "string" },
        "invoice_date": { "type": "string", "description": "ISO 8601 date, YYYY-MM-DD." },
        "due_date": { "type": ["string", "null"], "description": "ISO 8601 date, YYYY-MM-DD. Null if not printed." },
        "purchase_order_number": { "type": ["string", "null"], "description": "Customer PO number quoted on the invoice." },
        "bill_to_location": { "type": ["string", "null"], "description": "Name of the store or location billed or shipped to." },
        "currency": { "type": "string", "description": "ISO 4217 code, e.g. CAD or USD." },
        "lines": {
          "type": "array",
          "items": {
            "type": "object",
            "additionalProperties": false,
            "required": ["sku", "description", "quantity", "unit_price", "amount"],
            "properties": {
              "sku": { "type": ["string", "null"], "description": "Item or product code, if printed." },
              "description": { "type": "string" },
              "quantity": { "type": "number" },
              "unit_price": { "type": "number" },
              "amount": { "type": "number", "description": "Line total before tax." }
            }
          }
        },
        "taxes": {
          "type": "array",
          "items": {
            "type": "object",
            "additionalProperties": false,
            "required": ["kind", "rate_percent", "amount"],
            "properties": {
              "kind": { "type": "string", "enum": ["gst", "hst", "qst", "pst", "other"], "description": "TPS = gst, TVH = hst, TVQ = qst." },
              "rate_percent": { "type": "number", "description": "e.g. 13 for 13%." },
              "amount": { "type": "number" }
            }
          }
        },
        "subtotal": { "type": "number", "description": "Total before tax." },
        "total": { "type": "number", "description": "Amount due including tax." },
        "low_confidence_fields": {
          "type": "array",
          "items": { "type": "string" },
          "description": "Names of fields above that were hard to read or had to be inferred."
        }
      }
    }
    """;

    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public static Dictionary<string, JsonElement> AsDictionary() =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Json)!;

    public static Invoice Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<InvoiceDto>(json, Options)
                  ?? throw new InvalidOperationException("The extractor returned empty JSON.");
        return new Invoice
        {
            VendorName = dto.VendorName,
            VendorTaxNumber = dto.VendorGstHstNumber,
            VendorQstNumber = dto.VendorQstNumber,
            InvoiceNumber = dto.InvoiceNumber,
            InvoiceDate = DateOnly.Parse(dto.InvoiceDate),
            DueDate = dto.DueDate is { Length: > 0 } due ? DateOnly.Parse(due) : null,
            PurchaseOrderNumber = dto.PurchaseOrderNumber,
            BillToLocation = dto.BillToLocation,
            Currency = dto.Currency,
            Lines = dto.Lines.Select(l => new InvoiceLine
            {
                Sku = l.Sku, Description = l.Description, Quantity = l.Quantity, UnitPrice = l.UnitPrice, Amount = l.Amount,
            }).ToList(),
            Taxes = dto.Taxes.Select(t => new TaxLine { Kind = t.Kind, RatePercent = t.RatePercent, Amount = t.Amount }).ToList(),
            Subtotal = dto.Subtotal,
            Total = dto.Total,
            LowConfidenceFields = dto.LowConfidenceFields,
        };
    }

    private sealed record InvoiceDto(
        string VendorName, string? VendorGstHstNumber, string? VendorQstNumber, string InvoiceNumber, string InvoiceDate,
        string? DueDate, string? PurchaseOrderNumber, string? BillToLocation, string Currency,
        List<LineDto> Lines, List<TaxDto> Taxes, decimal Subtotal, decimal Total, List<string> LowConfidenceFields);

    private sealed record LineDto(string? Sku, string Description, decimal Quantity, decimal UnitPrice, decimal Amount);

    private sealed record TaxDto(TaxKind Kind, decimal RatePercent, decimal Amount);
}
