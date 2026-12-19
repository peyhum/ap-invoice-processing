using Anthropic;
using Anthropic.Models.Beta.Messages;
using Peyhum.Ap.Core;

namespace Peyhum.Ap.Extraction;

public sealed record ClaudeExtractorOptions
{
    public string Model { get; init; } = "claude-opus-5-5";

    /// <summary>How hard the model thinks. Medium suits most invoices; raise it for messy scans.</summary>
    public Effort Effort { get; init; } = Effort.Medium;
}

/// <summary>Reads an invoice PDF or image with Claude and returns it as structured data.</summary>
/// <remarks>
/// Credentials come from the environment: ANTHROPIC_API_KEY, or a profile from <c>ant auth login</c>.
/// </remarks>
public sealed class ClaudeInvoiceExtractor(AnthropicClient client, ClaudeExtractorOptions? options = null) : IInvoiceExtractor
{
    private readonly ClaudeExtractorOptions _options = options ?? new();

    public ClaudeInvoiceExtractor() : this(new AnthropicClient()) { }

    public async Task<Invoice> ExtractAsync(byte[] document, string mediaType, CancellationToken cancellationToken = default)
    {
        var data = Convert.ToBase64String(document);
        BetaContentBlockParam documentBlock = mediaType == "application/pdf"
            ? new BetaRequestDocumentBlock { Source = new BetaBase64PdfSource { Data = data } }
            : new BetaImageBlockParam { Source = new BetaBase64ImageSource { Data = data, MediaType = mediaType } };

        var response = await client.Beta.Messages.Create(new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = 16000,
            // If a safety classifier declines, the API retries on its recommended fallback model in the same call.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            OutputConfig = new BetaOutputConfig
            {
                Effort = _options.Effort,
                Format = new BetaJsonOutputFormat { Schema = InvoiceSchema.AsDictionary() },
            },
            Messages =
            [
                new BetaUserMessageParam
                {
                    Content = new List<BetaContentBlockParam>
                    {
                        documentBlock,
                        new BetaTextBlockParam { Text = InvoiceSchema.Instructions },
                    },
                },
            ],
        }, cancellationToken);

        if (response.StopReason == "refusal")
        {
            throw new InvoiceExtractionException($"The model declined to read this document ({response.StopDetails?.Category}).");
        }

        if (response.StopReason == "max_tokens")
        {
            throw new InvoiceExtractionException("The invoice was too long to read in one response.");
        }

        var json = string.Concat(response.Content
            .Select(b => b.TryPickText(out var text) ? text.Text : null)
            .Where(t => t is not null));

        return InvoiceSchema.Parse(json);
    }
}

public sealed class InvoiceExtractionException(string message) : Exception(message);
