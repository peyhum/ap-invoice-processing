# AP invoice processing

Open source accounts payable automation in .NET. It reads a supplier invoice (PDF or image), checks it the way a careful AP clerk would, and decides what happens next: approve it, send it to the right person, or stop it.

It comes as a library, a command-line tool and a web app, and works with Claude, OpenAI, any OpenAI-compatible endpoint (Azure OpenAI, Groq, vLLM, LM Studio) or a local Ollama model.

It's built for Canadian businesses with more than one location: GST, HST, QST and PST; English and French invoices; and approval limits that can differ by location.

```
 invoice.pdf ──► Extract ──► Check ──► Route
                 (any LLM)   vendor     auto-approve
                             duplicates needs approval → location manager / regional / controller
                             arithmetic blocked → AP exception queue
                             sales tax
                             PO match
```

## What it checks

| Check | Catches |
|---|---|
| **Arithmetic** | Lines that don't multiply out, a subtotal that doesn't add up, a wrong total |
| **Sales tax** | Rates that aren't real Canadian rates, wrong tax amounts, HST or QST charged with no registration number |
| **Vendor** | Vendors who aren't in the vendor master, a GST/HST number that differs from the one on file (a common sign of a fake invoice) |
| **Duplicates** | An invoice number already entered (even as `INV-0042` vs `inv 42`), or the same total from the same vendor within a week |
| **PO match** | Missing PO when the vendor requires one, an unknown PO, a PO issued to someone else, prices above the PO (2-way match), quantities not yet received (3-way match) |
| **Extraction confidence** | Fields the model had to infer are flagged for a person to check |

Errors block the invoice. Warnings send it to a person. A clean invoice matched to a PO and under the auto-approve limit is approved automatically. Limits and approvers are in [`approval-policy.json`](samples/data/approval-policy.json).

## Try it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

Run the checks on an invoice that's already been read (no API key needed):

```sh
dotnet run --project src/Peyhum.Ap.Cli -- check samples/11-price-variance.expected.json
```

Open the web app. It loads the 20 sample invoices from their answer keys, so it works with no API key:

```sh
dotnet run --project src/Peyhum.Ap.Web
```

Then open the address it prints. You get an overview, the invoice queue with filters, an invoice page with the checks, the PDF and approve or reject, an upload page, the vendor master, open POs, and a gallery of the UI components.

Read a PDF with Claude, then check and route it:

```sh
ant auth login        # or set ANTHROPIC_API_KEY
dotnet run --project src/Peyhum.Ap.Cli -- process samples/03-quebec-french-no-po.pdf
```

```
Distributions Mont-Royal Inc. · invoice F-2026-1187 · 2026-12-04 · 887.84 CAD
  Vendor: Distributions Mont-Royal Inc. (V003)
  PO:     none
  Checks: all passed
  Decision: NeedsApproval → location-manager. Needs a location-manager to approve 887.84: no PO to match against.
```

## Choosing a model

Claude is the default. Pick another provider with flags or environment variables; the web app reads the same variables.

| Provider | Example | Credentials |
|---|---|---|
| `claude` (default) | `process invoice.pdf` | `ant auth login` or `ANTHROPIC_API_KEY` |
| `openai` | `process invoice.pdf --provider openai --model <model>` | `OPENAI_API_KEY` |
| `openai-compatible` | `... --provider openai-compatible --endpoint https://host/v1 --model <model>` | `AP_LLM_API_KEY` |
| `ollama` | `... --provider ollama --model <vision model>` | none; Ollama on `localhost:11434` |

| Variable | Same as |
|---|---|
| `AP_LLM_PROVIDER` | `--provider` |
| `AP_LLM_MODEL` | `--model` |
| `AP_LLM_ENDPOINT` | `--endpoint` |
| `AP_LLM_API_KEY` | key for `openai-compatible` (or `openai`) |
| `AP_LLM_PDF_INPUT` | `--pdf native` sends the PDF itself; `--pdf text` sends the text from it, for models that only read text or images (default for Ollama) |

Every provider gets the same instructions and the same JSON schema, and its answer goes through the same parser and checks, so `eval` compares models like for like. Claude and OpenAI use strict structured outputs; other providers are asked for the schema and their answer is validated.

## Sample invoices and accuracy

[`samples/`](samples) has 20 invoices to a fictional four-location restaurant group, each with an answer key (`.expected.json`) and the decision it should get. They cover clean invoices, French invoices with TPS and TVQ, duplicates, maths and tax errors, unknown vendors, a changed GST/HST number, price variances, short receipts and missing POs. All the companies are made up.

Score a model against them (one model call per invoice; add `--provider` and `--model` to compare models):

```sh
dotnet run --project src/Peyhum.Ap.Cli -- eval samples
```

It reports field accuracy and how many invoices got the right decision. Run it on your own invoices by adding PDFs with answer keys next to them.

## Using it in your own code

```csharp
var masterData = JsonMasterData.Load("data");          // or your own IMasterData over your ERP
var validator  = InvoiceValidator.Default(masterData);
var router     = new ApprovalRouter(ApprovalPolicy.Load("data/approval-policy.json"));
var extractor  = new ClaudeInvoiceExtractor();         // or new ChatClientInvoiceExtractor(anyIChatClient)

var invoice    = await extractor.ExtractAsync(File.ReadAllBytes("invoice.pdf"), "application/pdf");
var result     = validator.Validate(invoice);
var decision   = router.Decide(invoice, result.PurchaseOrder, result.Findings);
```

`ChatClientInvoiceExtractor` takes any `Microsoft.Extensions.AI` `IChatClient`, so any provider with one works. `InvoicePipeline` in `Peyhum.Ap.Processing` wires all three steps together.

Each check is an `IInvoiceRule`, so you can add your own (GL coding, a vendor's contract prices, budget limits) and pass them to `InvoiceValidator`.

## Projects

| Project | What it holds |
|---|---|
| `Peyhum.Ap.Core` | The invoice, vendor, PO and finding models, and master data loading |
| `Peyhum.Ap.Extraction` | `ClaudeInvoiceExtractor` and `ChatClientInvoiceExtractor` (any `IChatClient`): read a PDF or image into an invoice against one JSON schema |
| `Peyhum.Ap.Validation` | The checks |
| `Peyhum.Ap.Approval` | The approval policy and router |
| `Peyhum.Ap.Processing` | `InvoicePipeline` (extract, check, route) and `ModelSettings` (pick a provider) |
| `Peyhum.Ap.Cli` | The `ap` command, the evaluation and the sample generator |
| `Peyhum.Ap.Web` | The web app: Blazor (Razor components) and Tailwind CSS, with its own component kit in `Components/UI` |

## The web app's components

`src/Peyhum.Ap.Web/Components/UI` holds a small kit written for this project: Button, Badge, Card, StatTile, DataTable, Tabs, Alert, EmptyState, Field, Dialog, FileDrop, PageHeader, DescriptionList, Spinner and Icon. See them at `/components` in the running app. They're plain Razor and Tailwind classes with no component library underneath, so you can copy them into your own app under the MIT license. Icons are [Lucide](https://lucide.dev) (ISC); see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The compiled stylesheet (`wwwroot/app.css`) is committed, so you only need Node to change styles:

```sh
cd src/Peyhum.Ap.Web
npm install
npm run css:watch     # rebuilds app.css as you edit .razor files
npm run icons         # after adding an icon name to scripts/icons.mjs
```

The web app keeps the queue in memory, so it resets when it restarts. For real use, put `IInvoiceStore` on a database and `IMasterData` on your accounting system, and add sign-in.

## Roadmap

- Export approved invoices to QuickBooks Online as bills, then Xero and NetSuite
- GL coding suggestions from the vendor's history
- An email inbox watcher, so invoices sent to `ap@` are picked up automatically
- Sign-in and a database-backed queue for the web app
- Vendor statement reconciliation

## Need this in your business?

This repo is the core. Running it for real across many locations means connecting it to your accounting system, your vendor master and your approval rules, and rolling it out with controls your auditors will accept. That's what [Peyhum](https://peyhum.com) does. [Get in touch](https://peyhum.com/#contact).

## License

[MIT](LICENSE). Use it, change it, sell it; just keep the copyright notice.
