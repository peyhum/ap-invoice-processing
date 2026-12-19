using System.Collections.Concurrent;
using System.Text.Json;
using Peyhum.Ap.Core;
using Peyhum.Ap.Processing;

namespace Peyhum.Ap.Web.Services;

public enum ReviewStatus
{
    /// <summary>Waiting: blocked invoices wait for a fix, others for an approver.</summary>
    Open,
    Approved,
    Rejected,
}

/// <summary>One invoice in the AP queue: the document, what the pipeline made of it, and what a person decided.</summary>
public sealed record InvoiceRecord
{
    public required string Id { get; init; }
    public required string FileName { get; init; }
    public required string MediaType { get; init; }
    public required byte[] Document { get; init; }
    public required ProcessedInvoice Result { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }

    /// <summary>Which model read it, or "answer key" for a sample loaded without a model call.</summary>
    public required string ReadBy { get; init; }

    public ReviewStatus Status { get; init; }
    public string? ReviewNote { get; init; }
    public DateTimeOffset? ReviewedAt { get; init; }

    public bool AwaitingApproval => Status == ReviewStatus.Open && Result.Decision.Outcome == ApprovalOutcome.NeedsApproval;
}

/// <summary>Where the AP queue is kept.</summary>
/// <remarks>The repo ships an in-memory store. Production would put this in a database.</remarks>
public interface IInvoiceStore
{
    IReadOnlyList<InvoiceRecord> All();
    InvoiceRecord? Find(string id);
    void Save(InvoiceRecord record);
}

public sealed class InMemoryInvoiceStore : IInvoiceStore
{
    private readonly ConcurrentDictionary<string, InvoiceRecord> _records = new();

    public IReadOnlyList<InvoiceRecord> All() => _records.Values.OrderByDescending(r => r.ReceivedAt).ToList();

    public InvoiceRecord? Find(string id) => _records.GetValueOrDefault(id);

    public void Save(InvoiceRecord record) => _records[record.Id] = record;

    /// <summary>
    /// Loads the sample invoices using their answer keys instead of a model, so the app has something
    /// to show without an API key. Uploads go through the configured model.
    /// </summary>
    public void SeedFromSamples(string samplesFolder, InvoicePipeline pipeline)
    {
        if (!Directory.Exists(samplesFolder)) return;

        var received = DateTimeOffset.Now.AddHours(-2);
        foreach (var keyFile in Directory.GetFiles(samplesFolder, "*.expected.json").Order())
        {
            var pdf = keyFile.Replace(".expected.json", ".pdf");
            if (!File.Exists(pdf)) continue;

            using var doc = JsonDocument.Parse(File.ReadAllText(keyFile));
            var invoice = doc.RootElement.GetProperty("invoice").Deserialize<Invoice>(JsonMasterData.SerializerOptions)!;
            var id = Path.GetFileNameWithoutExtension(pdf)[..2];
            received = received.AddMinutes(5);

            Save(new InvoiceRecord
            {
                Id = id,
                FileName = Path.GetFileName(pdf),
                MediaType = "application/pdf",
                Document = File.ReadAllBytes(pdf),
                Result = pipeline.Process(invoice),
                ReceivedAt = received,
                ReadBy = "answer key",
            });
        }
    }
}
