using Peyhum.Ap.Core;
using Peyhum.Ap.Processing;
using Peyhum.Ap.Web.Components;
using Peyhum.Ap.Web.Services;

var builder = WebApplication.CreateBuilder(args);

var options = builder.Configuration.GetSection("Ap").Get<ApOptions>() ?? new ApOptions();
string FromContentRoot(string path) => Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, path));
var dataFolder = FromContentRoot(options.DataFolder);

// The model comes from AP_LLM_* environment variables, the same ones the CLI reads.
var model = ModelSettings.FromEnvironment();
var masterData = JsonMasterData.Load(dataFolder);
var checksOnly = InvoicePipeline.ForDataFolder(dataFolder);

var store = new InMemoryInvoiceStore();
if (!string.IsNullOrWhiteSpace(options.SamplesFolder))
{
    store.SeedFromSamples(FromContentRoot(options.SamplesFolder), checksOnly);
}

builder.Services.AddSingleton(options);
builder.Services.AddSingleton(model);
builder.Services.AddSingleton<IMasterData>(masterData);
builder.Services.AddSingleton(checksOnly);
builder.Services.AddSingleton<IInvoiceStore>(store);
builder.Services.AddSingleton<ApService>();

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();

// The original document, for the invoice page's viewer.
app.MapGet("/documents/{id}", (string id, IInvoiceStore invoices) =>
    invoices.Find(id) is { } record
        ? Results.File(record.Document, record.MediaType, enableRangeProcessing: true)
        : Results.NotFound());

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
