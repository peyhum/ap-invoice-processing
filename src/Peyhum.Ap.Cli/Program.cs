using System.ClientModel;
using System.Text.Json;
using Peyhum.Ap.Cli;
using Peyhum.Ap.Core;
using Peyhum.Ap.Extraction;
using Peyhum.Ap.Processing;

const string Usage = """
    Peyhum AP invoice processing

    Usage:
      ap process <invoice.pdf|png|jpg> [options]   Read an invoice with a model, check it, and route it
      ap check <invoice.json> [--data <folder>]    Check and route an invoice that's already been read (no model call)
      ap eval <samples-folder> [options]           Read every sample and score the results against the answer key
      ap samples <folder>                          Write the sample invoices and master data

    Options:
      --data <folder>        vendors.json, purchase-orders.json, posted-invoices.json and approval-policy.json
                             (default: samples/data)
      --provider <name>      claude (default), openai, openai-compatible or ollama       env: AP_LLM_PROVIDER
      --model <id>           model id; required for every provider except claude          env: AP_LLM_MODEL
      --endpoint <url>       base URL for openai-compatible or ollama                     env: AP_LLM_ENDPOINT
      --pdf <native|text>    send the PDF itself, or the text pulled out of it            env: AP_LLM_PDF_INPUT

    Credentials:
      claude              `ant auth login`, or ANTHROPIC_API_KEY
      openai              OPENAI_API_KEY
      openai-compatible   AP_LLM_API_KEY (Azure OpenAI, Gemini, Mistral, Groq, LM Studio...)
      ollama              none; runs locally
    """;

if (args.Length < 2)
{
    Console.WriteLine(Usage);
    return 1;
}

var command = args[0];
var target = args[1];
var dataFolder = Option("--data") ?? Path.Combine("samples", "data");

var env = ModelSettings.FromEnvironment();
var model = env with
{
    Provider = Option("--provider") ?? env.Provider,
    Model = Option("--model") ?? env.Model,
    Endpoint = Option("--endpoint") ?? env.Endpoint,
    PdfInput = Option("--pdf") is { } pdf ? Enum.Parse<PdfInput>(pdf, ignoreCase: true) : env.PdfInput,
};

try
{
    switch (command)
    {
        case "samples":
            SampleInvoices.Write(target);
            Console.WriteLine($"Wrote sample invoices and master data to {Path.GetFullPath(target)}");
            return 0;

        case "check":
        {
            // Takes a plain invoice, or a sample answer key (which wraps one in "invoice").
            using var doc = JsonDocument.Parse(File.ReadAllText(target));
            var element = doc.RootElement.TryGetProperty("invoice", out var inner) ? inner : doc.RootElement;
            var invoice = element.Deserialize<Invoice>(JsonMasterData.SerializerOptions)
                          ?? throw new InvalidOperationException($"{target} is empty.");
            var result = InvoicePipeline.ForDataFolder(dataFolder).Process(invoice);
            Report.Print(result);
            return result.Decision.Outcome == ApprovalOutcome.Blocked ? 2 : 0;
        }

        case "process":
        {
            var result = await InvoicePipeline.ForDataFolder(dataFolder, model.CreateExtractor())
                .ProcessDocumentAsync(File.ReadAllBytes(target), InvoicePipeline.MediaTypeFor(target));
            Console.WriteLine($"Read with {model.Label}");
            Report.Print(result);
            return result.Decision.Outcome == ApprovalOutcome.Blocked ? 2 : 0;
        }

        case "eval":
            Console.WriteLine($"Reading samples with {model.Label}\n");
            return await Evaluation.RunAsync(target, model.CreateExtractor(), InvoicePipeline.ForDataFolder(dataFolder));

        default:
            Console.WriteLine(Usage);
            return 1;
    }
}
catch (Anthropic.Exceptions.AnthropicUnauthorizedException)
{
    Console.Error.WriteLine("Claude needs credentials: run `ant auth login`, or set ANTHROPIC_API_KEY.");
    return 1;
}
catch (Anthropic.Exceptions.AnthropicRateLimitException)
{
    Console.Error.WriteLine("Claude's rate limit was reached. Wait a minute and try again.");
    return 1;
}
catch (Anthropic.Exceptions.AnthropicApiException ex)
{
    Console.Error.WriteLine($"Claude API error: {ex.Message}");
    return 1;
}
catch (Anthropic.Exceptions.AnthropicException ex)
{
    Console.Error.WriteLine($"Couldn't reach Claude: {ex.Message}");
    return 1;
}
catch (ClientResultException ex)
{
    Console.Error.WriteLine($"{model.Provider} API error ({ex.Status}): {ex.Message}");
    return 1;
}
catch (HttpRequestException ex)
{
    Console.Error.WriteLine($"Couldn't reach {model.Provider}: {ex.Message}");
    return 1;
}
catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException or ArgumentException or InvoiceExtractionException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
