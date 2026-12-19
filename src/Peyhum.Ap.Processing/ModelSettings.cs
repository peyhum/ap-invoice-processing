using System.ClientModel;
using Anthropic;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;
using Peyhum.Ap.Core;
using Peyhum.Ap.Extraction;

namespace Peyhum.Ap.Processing;

/// <summary>Which model reads the invoices.</summary>
/// <remarks>
/// Claude is the default and uses its own SDK. Every other provider goes through
/// Microsoft.Extensions.AI, so adding one is a single case in <see cref="CreateExtractor"/>.
/// </remarks>
public sealed record ModelSettings
{
    /// <summary>claude, openai, openai-compatible or ollama.</summary>
    public string Provider { get; init; } = "claude";

    /// <summary>Model id. Optional for Claude (defaults to claude-opus-5-5); required for the others.</summary>
    public string? Model { get; init; }

    /// <summary>
    /// Base URL for openai-compatible (Azure OpenAI's /openai/v1/ endpoint, Gemini, Mistral, Groq, LM Studio...)
    /// or Ollama (defaults to http://localhost:11434).
    /// </summary>
    public string? Endpoint { get; init; }

    /// <summary>API key for openai or openai-compatible. Falls back to OPENAI_API_KEY, then AP_LLM_API_KEY.</summary>
    public string? ApiKey { get; init; }

    /// <summary>native sends the PDF; text sends the text pulled out of it. Ollama defaults to text.</summary>
    public PdfInput? PdfInput { get; init; }

    public static readonly string[] Providers = ["claude", "openai", "openai-compatible", "ollama"];

    /// <summary>Reads AP_LLM_PROVIDER, AP_LLM_MODEL, AP_LLM_ENDPOINT, AP_LLM_API_KEY and AP_LLM_PDF_INPUT.</summary>
    public static ModelSettings FromEnvironment() => new()
    {
        Provider = Env("AP_LLM_PROVIDER") ?? "claude",
        Model = Env("AP_LLM_MODEL"),
        Endpoint = Env("AP_LLM_ENDPOINT"),
        ApiKey = Env("AP_LLM_API_KEY"),
        PdfInput = Env("AP_LLM_PDF_INPUT") is { } p ? Enum.Parse<PdfInput>(p, ignoreCase: true) : null,
    };

    /// <summary>A short label for reports, e.g. "openai · gpt-x".</summary>
    public string Label => $"{Provider} · {Model ?? (Provider == "claude" ? new ClaudeExtractorOptions().Model : "?")}";

    public IInvoiceExtractor CreateExtractor()
    {
        switch (Provider.ToLowerInvariant())
        {
            case "claude":
                return new ClaudeInvoiceExtractor(new AnthropicClient(),
                    Model is null ? new() : new ClaudeExtractorOptions { Model = Model });

            case "openai":
            case "openai-compatible":
            {
                var model = RequireModel();
                var key = ApiKey ?? Env("OPENAI_API_KEY") ?? Env("AP_LLM_API_KEY")
                    ?? throw new InvalidOperationException($"{Provider} needs an API key: set OPENAI_API_KEY or AP_LLM_API_KEY.");
                var clientOptions = new OpenAIClientOptions();
                if (Provider != "openai")
                {
                    clientOptions.Endpoint = new Uri(Endpoint
                        ?? throw new InvalidOperationException("openai-compatible needs an endpoint: pass --endpoint or set AP_LLM_ENDPOINT."));
                }

                IChatClient chat = new OpenAI.Chat.ChatClient(model, new ApiKeyCredential(key), clientOptions).AsIChatClient();
                return new ChatClientInvoiceExtractor(chat, new() { PdfInput = PdfInput ?? Extraction.PdfInput.Native });
            }

            case "ollama":
            {
                IChatClient chat = new OllamaApiClient(new Uri(Endpoint ?? "http://localhost:11434"), RequireModel());
                return new ChatClientInvoiceExtractor(chat, new() { PdfInput = PdfInput ?? Extraction.PdfInput.Text });
            }

            default:
                throw new InvalidOperationException(
                    $"Unknown provider '{Provider}'. Use one of: {string.Join(", ", Providers)}.");
        }
    }

    private string RequireModel() => Model
        ?? throw new InvalidOperationException($"{Provider} needs a model: pass --model or set AP_LLM_MODEL.");

    private static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;
}
