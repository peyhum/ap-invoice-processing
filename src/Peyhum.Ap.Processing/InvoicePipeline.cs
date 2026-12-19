using Peyhum.Ap.Approval;
using Peyhum.Ap.Core;
using Peyhum.Ap.Validation;

namespace Peyhum.Ap.Processing;

/// <summary>Extract, check, then decide: the whole AP flow for one invoice.</summary>
public sealed class InvoicePipeline(IInvoiceExtractor extractor, InvoiceValidator validator, ApprovalRouter router)
{
    /// <summary>
    /// A pipeline over a data folder (vendors.json, purchase-orders.json, posted-invoices.json, approval-policy.json).
    /// Without an extractor it can only check invoices that have already been read.
    /// </summary>
    public static InvoicePipeline ForDataFolder(string dataFolder, IInvoiceExtractor? extractor = null)
    {
        var masterData = JsonMasterData.Load(dataFolder);
        var policy = ApprovalPolicy.Load(Path.Combine(dataFolder, "approval-policy.json"));
        return new InvoicePipeline(extractor ?? new NoExtractor(), InvoiceValidator.Default(masterData), new ApprovalRouter(policy));
    }

    public async Task<ProcessedInvoice> ProcessDocumentAsync(byte[] document, string mediaType, CancellationToken ct = default)
    {
        var invoice = await extractor.ExtractAsync(document, mediaType, ct);
        return Process(invoice);
    }

    /// <summary>Runs the checks and approval on an invoice that's already been read.</summary>
    public ProcessedInvoice Process(Invoice invoice)
    {
        var result = validator.Validate(invoice);
        return new ProcessedInvoice
        {
            Invoice = invoice,
            Vendor = result.Vendor,
            PurchaseOrder = result.PurchaseOrder,
            Findings = result.Findings,
            Decision = router.Decide(invoice, result.PurchaseOrder, result.Findings),
        };
    }

    /// <summary>Media type for a file name: PDF, PNG, JPG or WebP.</summary>
    public static string MediaTypeFor(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        var ext => throw new InvalidOperationException($"Can't read {ext} files. Use a PDF, PNG, JPG or WebP."),
    };

    public sealed class NoExtractor : IInvoiceExtractor
    {
        public Task<Invoice> ExtractAsync(byte[] document, string mediaType, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No model is set up to read documents.");
    }
}
