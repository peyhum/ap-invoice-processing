namespace Peyhum.Ap.Core;

/// <summary>Reads an invoice document (PDF or image) into an <see cref="Invoice"/>.</summary>
public interface IInvoiceExtractor
{
    Task<Invoice> ExtractAsync(byte[] document, string mediaType, CancellationToken cancellationToken = default);
}

/// <summary>Where the vendor master, open POs and posted invoices come from.</summary>
/// <remarks>
/// The repo ships a JSON-file version (<see cref="JsonMasterData"/>). In production this is
/// your ERP or accounting system: QuickBooks, Xero, NetSuite, Sage Intacct, Dynamics.
/// </remarks>
public interface IMasterData
{
    IReadOnlyList<Vendor> Vendors { get; }
    /// <summary>Open purchase orders.</summary>
    IReadOnlyList<PurchaseOrder> PurchaseOrders { get; }

    PurchaseOrder? FindPurchaseOrder(string number);
    IReadOnlyList<PostedInvoice> PostedInvoicesFor(string vendorId);
}
