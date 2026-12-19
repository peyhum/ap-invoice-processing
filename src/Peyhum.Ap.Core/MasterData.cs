namespace Peyhum.Ap.Core;

/// <summary>A supplier from the vendor master.</summary>
public sealed record Vendor
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Other names the vendor uses on invoices, e.g. a trade name.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    public string? TaxNumber { get; init; }
    public string? QstNumber { get; init; }

    /// <summary>When true, every invoice from this vendor must quote a PO.</summary>
    public bool RequiresPurchaseOrder { get; init; }

    /// <summary>Default GL account when a line can't be matched to a PO.</summary>
    public string? DefaultGlAccount { get; init; }
}

public sealed record PurchaseOrder
{
    public required string Number { get; init; }
    public required string VendorId { get; init; }
    public string? Location { get; init; }
    public IReadOnlyList<PurchaseOrderLine> Lines { get; init; } = [];
}

public sealed record PurchaseOrderLine
{
    public string? Sku { get; init; }
    public required string Description { get; init; }
    public required decimal QuantityOrdered { get; init; }

    /// <summary>Quantity on goods receipts so far, for 3-way match.</summary>
    public decimal QuantityReceived { get; init; }

    public required decimal UnitPrice { get; init; }
    public string? GlAccount { get; init; }
}

/// <summary>An invoice already entered in the accounting system, used to catch duplicates.</summary>
public sealed record PostedInvoice
{
    public required string VendorId { get; init; }
    public required string InvoiceNumber { get; init; }
    public required DateOnly InvoiceDate { get; init; }
    public required decimal Total { get; init; }
}
