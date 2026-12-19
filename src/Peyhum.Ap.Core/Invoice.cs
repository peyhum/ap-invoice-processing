namespace Peyhum.Ap.Core;

/// <summary>A supplier invoice as read from the document, before any checks.</summary>
public sealed record Invoice
{
    public required string VendorName { get; init; }

    /// <summary>GST/HST registration number, e.g. 123456789RT0001.</summary>
    public string? VendorTaxNumber { get; init; }

    /// <summary>Quebec QST registration number, e.g. 1234567890TQ0001.</summary>
    public string? VendorQstNumber { get; init; }

    public required string InvoiceNumber { get; init; }
    public required DateOnly InvoiceDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? PurchaseOrderNumber { get; init; }

    /// <summary>The location or store the invoice is billed or shipped to.</summary>
    public string? BillToLocation { get; init; }

    public string Currency { get; init; } = "CAD";
    public IReadOnlyList<InvoiceLine> Lines { get; init; } = [];
    public IReadOnlyList<TaxLine> Taxes { get; init; } = [];
    public required decimal Subtotal { get; init; }
    public required decimal Total { get; init; }

    /// <summary>Fields the extractor was unsure about. People should look at these first.</summary>
    public IReadOnlyList<string> LowConfidenceFields { get; init; } = [];
}

public sealed record InvoiceLine
{
    public string? Sku { get; init; }
    public required string Description { get; init; }
    public required decimal Quantity { get; init; }
    public required decimal UnitPrice { get; init; }
    public required decimal Amount { get; init; }
}

public sealed record TaxLine
{
    public required TaxKind Kind { get; init; }

    /// <summary>Rate as a percentage, e.g. 13 for 13% HST.</summary>
    public required decimal RatePercent { get; init; }

    public required decimal Amount { get; init; }
}

public enum TaxKind
{
    Gst,
    Hst,
    Qst,
    Pst,
    Other,
}
