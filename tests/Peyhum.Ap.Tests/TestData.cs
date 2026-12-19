using Peyhum.Ap.Core;

namespace Peyhum.Ap.Tests;

internal static class TestData
{
    public static readonly Vendor Produce = new()
    {
        Id = "V1", Name = "Lakeshore Produce Co.", TaxNumber = "812345671RT0001", RequiresPurchaseOrder = true,
    };

    public static readonly Vendor Linen = new() { Id = "V2", Name = "Northern Linen Services", TaxNumber = "845678904RT0001" };

    public static readonly PurchaseOrder Po = new()
    {
        Number = "PO-100",
        VendorId = "V1",
        Lines =
        [
            new() { Sku = "TOM", Description = "Roma tomatoes", QuantityOrdered = 10, QuantityReceived = 10, UnitPrice = 40m },
            new() { Sku = "ONI", Description = "Onions", QuantityOrdered = 5, QuantityReceived = 2, UnitPrice = 30m },
        ],
    };

    public static JsonMasterData MasterData(params PostedInvoice[] posted) => new([Produce, Linen], [Po], posted);

    /// <summary>A clean produce invoice: 10 tomatoes at 40.00 against PO-100, no tax.</summary>
    public static Invoice CleanInvoice() => new()
    {
        VendorName = "Lakeshore Produce Co.",
        VendorTaxNumber = "812345671RT0001",
        InvoiceNumber = "INV-1",
        InvoiceDate = new DateOnly(2026, 12, 1),
        PurchaseOrderNumber = "PO-100",
        Lines = [new() { Sku = "TOM", Description = "Roma tomatoes", Quantity = 10, UnitPrice = 40m, Amount = 400m }],
        Subtotal = 400m,
        Total = 400m,
    };

    /// <summary>A linen invoice with 13% HST and no PO.</summary>
    public static Invoice HstInvoice(decimal subtotal = 100m, decimal? hst = null) => new()
    {
        VendorName = "Northern Linen Services",
        VendorTaxNumber = "845678904RT0001",
        InvoiceNumber = "NL-1",
        InvoiceDate = new DateOnly(2026, 12, 1),
        Lines = [new() { Description = "Linen rental", Quantity = 1, UnitPrice = subtotal, Amount = subtotal }],
        Taxes = [new() { Kind = TaxKind.Hst, RatePercent = 13m, Amount = hst ?? Math.Round(subtotal * 0.13m, 2) }],
        Subtotal = subtotal,
        Total = subtotal + (hst ?? Math.Round(subtotal * 0.13m, 2)),
    };
}
