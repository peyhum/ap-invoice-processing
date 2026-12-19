using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Peyhum.Ap.Core;
using UglyToad.PdfPig;

namespace Peyhum.Ap.Extraction;

public enum PdfInput
{
    /// <summary>Send the PDF itself. Use for models that read PDFs (most hosted multimodal models).</summary>
    Native,

    /// <summary>Pull the text out of the PDF and send that. Use for models that only read text or images, such as most local models.</summary>
    Text,
}

public sealed record ChatClientExtractorOptions
{
    public PdfInput PdfInput { get; init; } = PdfInput.Native;
}

/// <summary>
/// Reads an invoice with any model that has a Microsoft.Extensions.AI <see cref="IChatClient"/>:
/// OpenAI, Azure OpenAI, Gemini, Mistral, a local model through Ollama, and others.
/// </summary>
/// <remarks>
/// For Claude, prefer <see cref="ClaudeInvoiceExtractor"/>, which uses Claude's own SDK and its PDF input,
/// effort control and refusal fallback. Every extractor gets the same instructions and schema, so
/// <c>ap eval</c> results can be compared across providers.
/// </remarks>
public sealed class ChatClientInvoiceExtractor(IChatClient client, ChatClientExtractorOptions? options = null) : IInvoiceExtractor
{
    private static readonly JsonElement Schema = JsonDocument.Parse(InvoiceSchema.Json).RootElement.Clone();
    private readonly ChatClientExtractorOptions _options = options ?? new();

    public async Task<Invoice> ExtractAsync(byte[] document, string mediaType, CancellationToken cancellationToken = default)
    {
        var contents = new List<AIContent>();
        if (mediaType == "application/pdf" && _options.PdfInput == PdfInput.Text)
        {
            contents.Add(new TextContent("Invoice text, page by page:\n\n" + PdfText(document)));
        }
        else
        {
            contents.Add(new DataContent(document, mediaType));
        }

        contents.Add(new TextContent(InvoiceSchema.Instructions));

        var response = await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, contents)],
            new ChatOptions
            {
                ResponseFormat = ChatResponseFormat.ForJsonSchema(Schema, "invoice", "A supplier invoice read from a document."),
            },
            cancellationToken);

        if (response.FinishReason == ChatFinishReason.Length)
        {
            throw new InvoiceExtractionException("The invoice was too long to read in one response.");
        }

        if (response.FinishReason == ChatFinishReason.ContentFilter)
        {
            throw new InvoiceExtractionException("The model's content filter declined to read this document.");
        }

        try
        {
            return InvoiceSchema.Parse(StripCodeFence(response.Text));
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            throw new InvoiceExtractionException($"The model's answer wasn't valid invoice JSON: {ex.Message}");
        }
    }

    private static string PdfText(byte[] pdf)
    {
        using var doc = PdfDocument.Open(pdf);
        var sb = new StringBuilder();
        foreach (var page in doc.GetPages())
        {
            sb.AppendLine($"--- Page {page.Number} ---");

            // Rebuild lines from word positions so table rows stay on one line.
            var lines = page.GetWords()
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 3))
                .OrderByDescending(g => g.Key)
                .Select(g => string.Join(' ', g.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)));
            foreach (var line in lines) sb.AppendLine(line);
        }

        return sb.ToString();
    }

    // Some models wrap JSON in ```json fences even when asked for a schema.
    private static string StripCodeFence(string text)
    {
        var t = text.Trim();
        if (!t.StartsWith("```", StringComparison.Ordinal)) return t;
        var start = t.IndexOf('\n') + 1;
        var end = t.LastIndexOf("```", StringComparison.Ordinal);
        return end > start ? t[start..end].Trim() : t;
    }
}
