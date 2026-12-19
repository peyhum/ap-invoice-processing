using Microsoft.Extensions.AI;
using Peyhum.Ap.Extraction;

namespace Peyhum.Ap.Tests;

public class ChatClientExtractorTests
{
    private const string Answer = """
        ```json
        {"vendor_name":"Lakeshore Produce Co.","vendor_gst_hst_number":"812345671RT0001","vendor_qst_number":null,
         "invoice_number":"LP-10301","invoice_date":"2026-12-01","due_date":null,"purchase_order_number":"PO-24001",
         "bill_to_location":null,"currency":"CAD","lines":[],"taxes":[],"subtotal":1697.5,"total":1697.5,"low_confidence_fields":[]}
        ```
        """;

    private static byte[] SamplePdf() => File.ReadAllBytes(Path.Combine(SampleSetTests.SamplesFolder, "01-clean-produce.pdf"));

    [Fact]
    public async Task Text_mode_sends_the_pdf_text_and_asks_for_the_schema()
    {
        var fake = new FakeChatClient(Answer);
        var extractor = new ChatClientInvoiceExtractor(fake, new() { PdfInput = PdfInput.Text });

        var invoice = await extractor.ExtractAsync(SamplePdf(), "application/pdf");

        Assert.Equal("LP-10301", invoice.InvoiceNumber);
        var sent = string.Join('\n', fake.LastMessages!.SelectMany(m => m.Contents).OfType<TextContent>().Select(t => t.Text));
        Assert.Contains("Lakeshore Produce Co.", sent);
        Assert.Contains("Romaine lettuce, case of 24", sent);
        Assert.DoesNotContain(fake.LastMessages!.SelectMany(m => m.Contents), c => c is DataContent);
        Assert.IsType<ChatResponseFormatJson>(fake.LastOptions!.ResponseFormat);
    }

    [Fact]
    public async Task Native_mode_sends_the_pdf_itself()
    {
        var fake = new FakeChatClient(Answer);
        await new ChatClientInvoiceExtractor(fake).ExtractAsync(SamplePdf(), "application/pdf");

        var data = Assert.Single(fake.LastMessages!.SelectMany(m => m.Contents).OfType<DataContent>());
        Assert.Equal("application/pdf", data.MediaType);
    }

    [Fact]
    public async Task Answer_that_is_not_invoice_json_is_reported_clearly()
    {
        var extractor = new ChatClientInvoiceExtractor(new FakeChatClient("Sorry, I can't read that."));
        await Assert.ThrowsAsync<InvoiceExtractionException>(() => extractor.ExtractAsync([1, 2, 3], "image/png"));
    }

    private sealed class FakeChatClient(string answer) : IChatClient
    {
        public List<ChatMessage>? LastMessages { get; private set; }
        public ChatOptions? LastOptions { get; private set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            LastMessages = messages.ToList();
            LastOptions = options;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)) { FinishReason = ChatFinishReason.Stop });
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
