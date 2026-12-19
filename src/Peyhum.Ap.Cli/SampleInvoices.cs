using System.Globalization;
using System.Text.Json;
using Peyhum.Ap.Approval;
using Peyhum.Ap.Core;
using Peyhum.Ap.Processing;
using Peyhum.Ap.Validation;

namespace Peyhum.Ap.Cli;

/// <summary>
/// Writes the sample set: invoices to a fictional four-location restaurant group, each with an
/// answer key, plus the master data they're checked against. Every company here is made up.
/// </summary>
internal static class SampleInvoices
{
    private const string Customer = "Harbourline Restaurant Group";

    private static readonly Dictionary<string, string[]> Locations = new()
    {
        ["Toronto - King St"] = ["412 King St W", "Toronto ON  M5V 1K2"],
        ["Ottawa - Glebe"] = ["781 Bank St", "Ottawa ON  K1S 3V5"],
        ["Montreal - Plateau"] = ["4120 boul. Saint-Laurent", "Montréal QC  H2W 1Y8"],
        ["Halifax - Waterfront"] = ["1869 Upper Water St", "Halifax NS  B3J 1S9"],
    };

    private static readonly Vendor Lakeshore = new()
    {
        Id = "V001", Name = "Lakeshore Produce Co.", TaxNumber = "812345671RT0001", RequiresPurchaseOrder = true,
    };

    private static readonly Vendor Bluewater = new()
    {
        Id = "V002", Name = "Bluewater Seafood Ltd.", TaxNumber = "823456782RT0001", RequiresPurchaseOrder = true,
    };

    private static readonly Vendor MontRoyal = new()
    {
        Id = "V003", Name = "Distributions Mont-Royal Inc.", Aliases = ["Distributions Mont Royal"],
        TaxNumber = "834567893RT0001", QstNumber = "1234567890TQ0001", DefaultGlAccount = "5410",
    };

    private static readonly Vendor NorthernLinen = new()
    {
        Id = "V004", Name = "Northern Linen Services", TaxNumber = "845678904RT0001", DefaultGlAccount = "6420",
    };

    private static readonly Vendor AtlanticKitchen = new()
    {
        Id = "V005", Name = "Atlantic Kitchen Supply Ltd.", TaxNumber = "856789015RT0001", RequiresPurchaseOrder = true,
    };

    private static readonly Vendor CityWaste = new()
    {
        Id = "V006", Name = "CityWaste Disposal Inc.", TaxNumber = "867890126RT0001", DefaultGlAccount = "6450",
    };

    private static readonly Dictionary<string, string[]> VendorAddresses = new()
    {
        [Lakeshore.Name] = ["88 Queens Quay E, Unit 4", "Toronto ON  M5E 1R4"],
        [Bluewater.Name] = ["15 Fisherman's Wharf Rd", "Lunenburg NS  B0J 2C0"],
        [MontRoyal.Name] = ["2250 rue Ontario Est", "Montréal QC  H2K 1W1"],
        [NorthernLinen.Name] = ["940 Industrial Pkwy", "Mississauga ON  L5T 2B1"],
        [AtlanticKitchen.Name] = ["33 Akerley Blvd", "Dartmouth NS  B3B 1J7"],
        [CityWaste.Name] = ["120 Commissioners St", "Toronto ON  M4M 1A1"],
        ["Prairie Spice Traders"] = ["402 9 Ave SE", "Calgary AB  T2G 0R9"],
    };

    private static List<PurchaseOrder> PurchaseOrders() =>
    [
        Po("PO-24001", Lakeshore, "Toronto - King St",
            Line("LP-ROM", "Romaine lettuce, case of 24", 20, 20, 38.50m),
            Line("LP-TOM", "Roma tomatoes, 25 lb case", 15, 15, 42.00m),
            Line("LP-ONI", "Yellow onions, 50 lb bag", 10, 10, 29.75m)),
        Po("PO-24002", Bluewater, "Halifax - Waterfront",
            Line("BW-SAL", "Atlantic salmon fillet (kg)", 40, 40, 24.90m),
            Line("BW-SCA", "Digby scallops (kg)", 10, 10, 52.00m)),
        Po("PO-24003", AtlanticKitchen, "Ottawa - Glebe",
            Line("AK-KNF", "Chef knife set, 5 piece", 4, 4, 189.00m),
            Line("AK-PAN", "Half sheet pans, 12-pack", 6, 3, 96.00m)),
        Po("PO-24004", MontRoyal, "Montreal - Plateau",
            Line("MR-DEG", "Nettoyant dégraissant 4 L", 12, 12, 21.50m),
            Line("MR-GNT", "Gants nitrile, boîte de 100", 20, 20, 11.75m)),
        Po("PO-24005", AtlanticKitchen, "Toronto - King St",
            Line("AK-BLD", "Commercial blender, 3.5 hp", 2, 2, 1450.00m)),
        Po("PO-24006", Bluewater, "Toronto - King St",
            Line("BW-SAL", "Atlantic salmon fillet (kg)", 30, 30, 24.90m)),
        Po("PO-24007", Lakeshore, "Ottawa - Glebe",
            Line("LP-TOM", "Roma tomatoes, 25 lb case", 10, 10, 42.00m),
            Line("LP-ONI", "Yellow onions, 50 lb bag", 6, 6, 29.75m)),
        Po("PO-24008", AtlanticKitchen, "Halifax - Waterfront",
            Line("AK-CMP", "Walk-in cooler compressor", 1, 1, 8400.00m)),
        Po("PO-24009", AtlanticKitchen, "Toronto - King St",
            Line("AK-TNG", "Tongs 12 in, 6-pack", 10, 10, 27.00m),
            Line("AK-LDL", "Ladles 8 oz, 4-pack", 5, 5, 33.50m)),
    ];

    private sealed record Sample(string Id, string Scenario, Invoice Invoice, bool French = false, string DateFormat = "yyyy-MM-dd");

    private static List<Sample> Samples()
    {
        // Fresh produce and seafood are zero-rated basic groceries in Canada, so those invoices carry no tax.
        var hstOn = (TaxKind.Hst, 13m);
        var hstNs = (TaxKind.Hst, 14m);
        var gst = (TaxKind.Gst, 5m);
        var qst = (TaxKind.Qst, 9.975m);

        return
        [
            new("01-clean-produce", "Clean invoice matched to its PO: auto-approved",
                Build(Lakeshore, "LP-10301", "2026-12-01", "PO-24001", "Toronto - King St",
                    [("LP-ROM", "Romaine lettuce, case of 24", 20, 38.50m), ("LP-TOM", "Roma tomatoes, 25 lb case", 15, 42.00m), ("LP-ONI", "Yellow onions, 50 lb bag", 10, 29.75m)])),
            new("02-clean-seafood-halifax", "Clean Nova Scotia invoice: auto-approved",
                Build(Bluewater, "BW-000862", "2026-12-02", "PO-24002", "Halifax - Waterfront",
                    [("BW-SAL", "Atlantic salmon fillet (kg)", 40, 24.90m), ("BW-SCA", "Digby scallops (kg)", 10, 52.00m)])),
            new("03-quebec-french-no-po", "French invoice with TPS and TVQ, no PO: goes to a person",
                Build(MontRoyal, "F-2026-1187", "2026-12-04", null, "Montreal - Plateau",
                    [("MR-DEG", "Nettoyant dégraissant 4 L", 12, 21.50m), ("MR-GNT", "Gants nitrile, boîte de 100", 20, 11.75m), ("MR-SAC", "Sacs à ordures robustes, paquet de 100", 8, 34.90m)],
                    [gst, qst]), French: true, DateFormat: @"dd\/MM\/yyyy"),
            new("04-service-no-po", "Linen service with no PO: goes to the location manager",
                Build(NorthernLinen, "NL-5540", "2026-12-09", null, "Ottawa - Glebe",
                    [(null, "Table linen rental", 120, 1.85m), (null, "Napkin rental", 400, 0.32m), (null, "Chef coat laundering", 18, 2.75m)],
                    [hstOn])),
            new("05-duplicate-number", "Invoice number already entered: blocked",
                Build(Lakeshore, "LP-10233", "2026-11-20", "PO-24007", "Ottawa - Glebe",
                    [("LP-TOM", "Roma tomatoes, 25 lb case", 10, 42.00m), ("LP-ONI", "Yellow onions, 50 lb bag", 6, 29.75m)])),
            new("06-possible-duplicate", "Same total as a recent invoice under a new number: flagged",
                Build(NorthernLinen, "NL-5534", "2026-12-02", null, "Toronto - King St",
                    [(null, "Table linen rental", 110, 1.85m), (null, "Napkin rental", 380, 0.32m), (null, "Chef coat laundering", 14, 2.75m)],
                    [hstOn])),
            new("07-line-math-error", "A line doesn't multiply out: blocked",
                Build(AtlanticKitchen, "AKS-77120", "2026-12-03", "PO-24009", "Toronto - King St",
                    [("AK-TNG", "Tongs 12 in, 6-pack", 10, 27.00m), ("AK-LDL", "Ladles 8 oz, 4-pack", 5, 33.50m)],
                    [hstOn], printedLineAmount: (0, 290.00m))),
            new("08-tax-amount-error", "HST amount is wrong: blocked",
                Build(AtlanticKitchen, "AKS-77131", "2026-12-05", "PO-24009", "Toronto - King St",
                    [("AK-TNG", "Tongs 12 in, 6-pack", 10, 27.00m), ("AK-LDL", "Ladles 8 oz, 4-pack", 5, 33.50m)],
                    [hstOn], taxError: 10.00m)),
            new("09-unknown-vendor", "Vendor not in the vendor master: blocked",
                Build(new Vendor { Id = "", Name = "Prairie Spice Traders", TaxNumber = "878901237RT0001" }, "PST-3391", "2026-12-07", null, "Toronto - King St",
                    [("PS-PAP", "Smoked paprika, 1 kg", 6, 18.40m), ("PS-CUM", "Ground cumin, 1 kg", 4, 16.25m)])),
            new("10-tax-number-mismatch", "GST/HST number differs from the one on file: flagged",
                Build(Bluewater with { TaxNumber = "823456782RT0009" }, "BW-000879", "2026-12-08", "PO-24006", "Toronto - King St",
                    [("BW-SAL", "Atlantic salmon fillet (kg)", 30, 24.90m)])),
            new("11-price-variance", "Tomatoes invoiced above the PO price: flagged",
                Build(Lakeshore, "LP-10322", "2026-12-08", "PO-24001", "Toronto - King St",
                    [("LP-ROM", "Romaine lettuce, case of 24", 20, 38.50m), ("LP-TOM", "Roma tomatoes, 25 lb case", 15, 46.00m)])),
            new("12-not-yet-received", "Invoiced for more sheet pans than were received: flagged",
                Build(AtlanticKitchen, "AKS-77098", "2026-12-01", "PO-24003", "Ottawa - Glebe",
                    [("AK-KNF", "Chef knife set, 5 piece", 4, 189.00m), ("AK-PAN", "Half sheet pans, 12-pack", 6, 96.00m)],
                    [hstOn])),
            new("13-over-auto-approve-limit", "Clean, but over the auto-approve limit: location manager",
                Build(AtlanticKitchen, "AKS-77140", "2026-12-06", "PO-24005", "Toronto - King St",
                    [("AK-BLD", "Commercial blender, 3.5 hp", 2, 1450.00m)], [hstOn])),
            new("14-large-equipment", "Large equipment invoice: regional manager",
                Build(AtlanticKitchen, "AKS-77155", "2026-12-10", "PO-24008", "Halifax - Waterfront",
                    [("AK-CMP", "Walk-in cooler compressor", 1, 8400.00m)], [hstNs])),
            new("15-missing-required-po", "Vendor requires a PO and none is quoted: blocked",
                Build(Bluewater, "BW-000884", "2026-12-09", null, "Halifax - Waterfront",
                    [("BW-SCA", "Digby scallops (kg)", 8, 52.00m)])),
            new("16-po-not-found", "PO number doesn't exist: blocked",
                Build(Lakeshore, "LP-10340", "2026-12-10", "PO-29999", "Toronto - King St",
                    [("LP-ONI", "Yellow onions, 50 lb bag", 8, 29.75m)])),
            new("17-po-other-vendor", "PO belongs to a different vendor: blocked",
                Build(AtlanticKitchen, "AKS-77160", "2026-12-11", "PO-24001", "Toronto - King St",
                    [("AK-TNG", "Tongs 12 in, 6-pack", 4, 27.00m)], [hstOn])),
            new("18-missing-gst-number", "Charges HST with no GST/HST number: blocked",
                Build(CityWaste with { TaxNumber = null }, "CW-88140", "2026-12-12", null, "Toronto - King St",
                    [(null, "Waste pickup, 6 yd bin", 8, 28.50m), (null, "Recycling pickup", 4, 12.00m)], [hstOn])),
            new("19-quebec-clean-po", "Clean Quebec invoice with GST and QST: auto-approved",
                Build(MontRoyal, "F-2026-1203", "2026-12-11", "PO-24004", "Montreal - Plateau",
                    [("MR-DEG", "Nettoyant dégraissant 4 L", 12, 21.50m), ("MR-GNT", "Gants nitrile, boîte de 100", 20, 11.75m)],
                    [gst, qst]), French: true, DateFormat: @"dd\/MM\/yyyy"),
            new("20-long-date-leading-zeros", "Written-out date and zero-padded number: auto-approved",
                Build(Bluewater, "BW-000871", "2026-12-03", "PO-24006", "Toronto - King St",
                    [("BW-SAL", "Atlantic salmon fillet (kg)", 30, 24.90m)]), DateFormat: "MMMM d, yyyy"),
        ];
    }

    public static void Write(string folder)
    {
        var dataFolder = Path.Combine(folder, "data");
        Directory.CreateDirectory(dataFolder);

        var samples = Samples();
        var vendors = new List<Vendor> { Lakeshore, Bluewater, MontRoyal, NorthernLinen, AtlanticKitchen, CityWaste };
        var purchaseOrders = PurchaseOrders();

        // Earlier invoices already in the books. Two of the samples collide with them on purpose.
        var posted = new List<PostedInvoice>
        {
            new() { VendorId = Lakeshore.Id, InvoiceNumber = "LP-10233", InvoiceDate = new(2026, 11, 20),
                    Total = samples.Single(s => s.Id.StartsWith("05")).Invoice.Total },
            new() { VendorId = NorthernLinen.Id, InvoiceNumber = "NL-5521", InvoiceDate = new(2026, 11, 28),
                    Total = samples.Single(s => s.Id.StartsWith("06")).Invoice.Total },
            new() { VendorId = CityWaste.Id, InvoiceNumber = "CW-88012", InvoiceDate = new(2026, 11, 15), Total = 265.55m },
        };
        var policy = new ApprovalPolicy();

        WriteJson(Path.Combine(dataFolder, "vendors.json"), vendors);
        WriteJson(Path.Combine(dataFolder, "purchase-orders.json"), purchaseOrders);
        WriteJson(Path.Combine(dataFolder, "posted-invoices.json"), posted);
        WriteJson(Path.Combine(dataFolder, "approval-policy.json"), policy);

        // The answer key's expected decision comes from running the pipeline on the correct reading.
        var masterData = new JsonMasterData(vendors, purchaseOrders, posted);
        var pipeline = new InvoicePipeline(new InvoicePipeline.NoExtractor(), InvoiceValidator.Default(masterData), new ApprovalRouter(policy));

        foreach (var sample in samples)
        {
            File.WriteAllBytes(Path.Combine(folder, sample.Id + ".pdf"), Render(sample));
            var outcome = pipeline.Process(sample.Invoice).Decision.Outcome;
            WriteJson(Path.Combine(folder, sample.Id + ".expected.json"), new SampleAnswer(sample.Invoice, outcome, sample.Scenario));
        }
    }

    private static Invoice Build(
        Vendor vendor, string number, string date, string? po, string location,
        (string? Sku, string Description, decimal Quantity, decimal UnitPrice)[] lines,
        (TaxKind Kind, decimal Rate)[]? taxes = null,
        (int Index, decimal Amount)? printedLineAmount = null,
        decimal taxError = 0m)
    {
        var invoiceLines = lines.Select((l, i) => new InvoiceLine
        {
            Sku = l.Sku, Description = l.Description, Quantity = l.Quantity, UnitPrice = l.UnitPrice,
            Amount = printedLineAmount is { } p && p.Index == i ? p.Amount : Money(l.Quantity * l.UnitPrice),
        }).ToList();

        var subtotal = invoiceLines.Sum(l => l.Amount);
        var taxLines = (taxes ?? []).Select((t, i) => new TaxLine
        {
            Kind = t.Kind, RatePercent = t.Rate, Amount = Money(subtotal * t.Rate / 100m) + (i == 0 ? taxError : 0m),
        }).ToList();

        var invoiceDate = DateOnly.Parse(date, CultureInfo.InvariantCulture);
        return new Invoice
        {
            VendorName = vendor.Name,
            VendorTaxNumber = vendor.TaxNumber,
            VendorQstNumber = vendor.QstNumber,
            InvoiceNumber = number,
            InvoiceDate = invoiceDate,
            DueDate = invoiceDate.AddDays(30),
            PurchaseOrderNumber = po,
            BillToLocation = location,
            Lines = invoiceLines,
            Taxes = taxLines,
            Subtotal = subtotal,
            Total = subtotal + taxLines.Sum(t => t.Amount),
        };
    }

    private static byte[] Render(Sample sample)
    {
        var inv = sample.Invoice;
        var fr = sample.French;
        var culture = CultureInfo.GetCultureInfo(fr ? "fr-CA" : "en-CA");
        string T(string en, string french) => fr ? french : en;
        string Amount(decimal d) => fr
            ? d.ToString("#,##0.00", culture).Replace(' ', ' ').Replace(' ', ' ') + " $"
            : d.ToString("#,##0.00", culture);
        string Date(DateOnly d) => d.ToString(sample.DateFormat, culture);

        var pdf = new PdfWriter();

        // Supplier block
        pdf.Text(50, 740, inv.VendorName, 18, bold: true);
        var y = 722.0;
        foreach (var line in VendorAddresses[inv.VendorName]) { pdf.Text(50, y, line, 9); y -= 12; }
        if (inv.VendorTaxNumber is not null) { pdf.Text(50, y, $"{T("GST/HST No.:", "N° TPS/TVH :")} {inv.VendorTaxNumber}", 9); y -= 12; }
        if (inv.VendorQstNumber is not null) { pdf.Text(50, y, $"{T("QST No.:", "N° TVQ :")} {inv.VendorQstNumber}", 9); }

        // Invoice details
        pdf.Text(400, 740, T("INVOICE", "FACTURE"), 22, bold: true);
        var details = new List<(string, string)>
        {
            (T("Invoice No.", "N° de facture"), inv.InvoiceNumber),
            (T("Invoice date", "Date"), Date(inv.InvoiceDate)),
            (T("Due date", "Échéance"), inv.DueDate is { } due ? Date(due) : ""),
        };
        if (inv.PurchaseOrderNumber is not null) details.Add((T("Your PO", "Votre bon de commande"), inv.PurchaseOrderNumber));
        y = 716;
        foreach (var (label, value) in details) { pdf.Text(400, y, label, 9).Text(495, y, value, 9, bold: true); y -= 13; }

        // Customer block
        pdf.Text(50, 640, T("BILL TO", "FACTURER À"), 9, bold: true);
        pdf.Text(50, 626, Customer, 10);
        pdf.Text(50, 613, inv.BillToLocation!, 10);
        y = 600;
        foreach (var line in Locations[inv.BillToLocation!]) { pdf.Text(50, y, line, 10); y -= 13; }

        // Lines
        y = 540;
        pdf.Line(50, y + 14, 562, y + 14);
        pdf.Text(50, y, T("Item", "Article"), 9, bold: true)
           .Text(120, y, T("Description", "Description"), 9, bold: true)
           .TextRight(400, y, T("Qty", "Qté"), 9, bold: true)
           .TextRight(480, y, T("Unit price", "Prix unitaire"), 9, bold: true)
           .TextRight(562, y, T("Amount", "Montant"), 9, bold: true);
        pdf.Line(50, y - 6, 562, y - 6);
        y -= 22;
        foreach (var line in inv.Lines)
        {
            pdf.Text(50, y, line.Sku ?? "", 9)
               .Text(120, y, line.Description, 9)
               .TextRight(400, y, line.Quantity.ToString("0.##", culture), 9)
               .TextRight(480, y, Amount(line.UnitPrice), 9)
               .TextRight(562, y, Amount(line.Amount), 9);
            y -= 16;
        }

        // Totals
        pdf.Line(330, y + 4, 562, y + 4);
        y -= 12;
        pdf.Text(340, y, T("Subtotal", "Sous-total"), 10).TextRight(562, y, Amount(inv.Subtotal), 10);
        foreach (var tax in inv.Taxes)
        {
            y -= 15;
            var name = (tax.Kind, fr) switch
            {
                (TaxKind.Gst, true) => "TPS", (TaxKind.Qst, true) => "TVQ", (TaxKind.Hst, true) => "TVH",
                _ => tax.Kind.ToString().ToUpperInvariant(),
            };
            pdf.Text(340, y, $"{name} {tax.RatePercent.ToString("0.###", culture)} %", 10).TextRight(562, y, Amount(tax.Amount), 10);
        }

        y -= 20;
        pdf.Text(340, y, T("TOTAL DUE (CAD)", "TOTAL À PAYER (CAD)"), 11, bold: true).TextRight(562, y, Amount(inv.Total), 11, bold: true);

        pdf.Text(50, 90, T("Terms: Net 30. Please quote the invoice number with your payment.",
                           "Conditions : net 30 jours. Veuillez indiquer le numéro de facture avec votre paiement."), 8);
        pdf.Text(50, 78, T("Sample invoice from github.com/peyhum/ap-invoice-processing. All companies are fictional.",
                           "Facture d'exemple de github.com/peyhum/ap-invoice-processing. Toutes les entreprises sont fictives."), 7);
        return pdf.ToBytes();
    }

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static PurchaseOrder Po(string number, Vendor vendor, string location, params PurchaseOrderLine[] lines) =>
        new() { Number = number, VendorId = vendor.Id, Location = location, Lines = lines };

    private static PurchaseOrderLine Line(string sku, string description, decimal ordered, decimal received, decimal price) =>
        new() { Sku = sku, Description = description, QuantityOrdered = ordered, QuantityReceived = received, UnitPrice = price };

    private static void WriteJson<T>(string path, T value) =>
        File.WriteAllText(path, JsonSerializer.Serialize(value, JsonMasterData.SerializerOptions) + Environment.NewLine);
}
