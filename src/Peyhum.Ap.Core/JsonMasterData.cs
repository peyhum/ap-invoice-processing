using System.Text.Json;
using System.Text.Json.Serialization;

namespace Peyhum.Ap.Core;

/// <summary>Master data kept in JSON files: vendors.json, purchase-orders.json, posted-invoices.json.</summary>
public sealed class JsonMasterData : IMasterData
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly Dictionary<string, PurchaseOrder> _purchaseOrders;
    private readonly List<PostedInvoice> _posted;

    public JsonMasterData(IEnumerable<Vendor> vendors, IEnumerable<PurchaseOrder> purchaseOrders, IEnumerable<PostedInvoice> posted)
    {
        Vendors = vendors.ToList();
        _purchaseOrders = purchaseOrders.ToDictionary(p => Normalize.Reference(p.Number));
        _posted = posted.ToList();
    }

    public IReadOnlyList<Vendor> Vendors { get; }

    public IReadOnlyList<PurchaseOrder> PurchaseOrders => _purchaseOrders.Values.OrderBy(p => p.Number).ToList();

    public PurchaseOrder? FindPurchaseOrder(string number) =>
        _purchaseOrders.GetValueOrDefault(Normalize.Reference(number));

    public IReadOnlyList<PostedInvoice> PostedInvoicesFor(string vendorId) =>
        _posted.Where(p => p.VendorId == vendorId).ToList();

    /// <summary>Loads the three files from a folder. A missing file counts as empty.</summary>
    public static JsonMasterData Load(string folder) => new(
        Read<Vendor>(Path.Combine(folder, "vendors.json")),
        Read<PurchaseOrder>(Path.Combine(folder, "purchase-orders.json")),
        Read<PostedInvoice>(Path.Combine(folder, "posted-invoices.json")));

    private static List<T> Read<T>(string path) =>
        File.Exists(path)
            ? JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), SerializerOptions) ?? []
            : [];
}
