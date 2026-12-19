using Peyhum.Ap.Core;
using Peyhum.Ap.Processing;

namespace Peyhum.Ap.Web.Services;

/// <summary>Settings from the "Ap" section of appsettings.json.</summary>
public sealed record ApOptions
{
    /// <summary>Folder with vendors.json, purchase-orders.json, posted-invoices.json and approval-policy.json.</summary>
    public string DataFolder { get; init; } = Path.Combine("..", "..", "samples", "data");

    /// <summary>Sample invoices to load at startup. Empty to start with an empty queue.</summary>
    public string? SamplesFolder { get; init; } = Path.Combine("..", "..", "samples");

    /// <summary>Largest upload accepted, in megabytes.</summary>
    public int MaxUploadMegabytes { get; init; } = 20;
}

/// <summary>What the pages call: read an uploaded invoice, approve, reject.</summary>
public sealed class ApService(IInvoiceStore store, IMasterData masterData, InvoicePipeline checksOnly, ModelSettings model)
{
    public ModelSettings Model => model;
    public IMasterData MasterData => masterData;
    public IInvoiceStore Store => store;

    /// <summary>Reads a document with the configured model, runs the checks, and adds it to the queue.</summary>
    public async Task<InvoiceRecord> ProcessUploadAsync(string fileName, byte[] document, CancellationToken ct)
    {
        var mediaType = InvoicePipeline.MediaTypeFor(fileName);
        var invoice = await model.CreateExtractor().ExtractAsync(document, mediaType, ct);
        var record = new InvoiceRecord
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            FileName = fileName,
            MediaType = mediaType,
            Document = document,
            Result = checksOnly.Process(invoice),
            ReceivedAt = DateTimeOffset.Now,
            ReadBy = model.Label,
        };
        store.Save(record);
        return record;
    }

    public InvoiceRecord Review(string id, ReviewStatus status, string? note)
    {
        var record = store.Find(id) ?? throw new InvalidOperationException($"No invoice {id}.");
        if (status == ReviewStatus.Approved && record.Result.Decision.Outcome == ApprovalOutcome.Blocked)
        {
            throw new InvalidOperationException("A blocked invoice can't be approved until its errors are fixed.");
        }

        var updated = record with { Status = status, ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim(), ReviewedAt = DateTimeOffset.Now };
        store.Save(updated);
        return updated;
    }
}
