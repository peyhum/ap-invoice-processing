using Peyhum.Ap.Core;

namespace Peyhum.Ap.Cli;

internal static class Report
{
    public static void Print(ProcessedInvoice result)
    {
        var inv = result.Invoice;
        Console.WriteLine($"{inv.VendorName} · invoice {inv.InvoiceNumber} · {inv.InvoiceDate:yyyy-MM-dd} · {inv.Total:N2} {inv.Currency}");
        Console.WriteLine($"  Vendor: {(result.Vendor is { } v ? $"{v.Name} ({v.Id})" : "not found")}");
        Console.WriteLine($"  PO:     {(result.PurchaseOrder?.Number ?? inv.PurchaseOrderNumber ?? "none")}");

        if (result.Findings.Count == 0)
        {
            Console.WriteLine("  Checks: all passed");
        }
        else
        {
            Console.WriteLine("  Checks:");
            foreach (var f in result.Findings.OrderByDescending(f => f.Severity))
            {
                Console.WriteLine($"    [{f.Severity.ToString().ToUpperInvariant(),-7}] {f.Message}");
            }
        }

        var d = result.Decision;
        Console.WriteLine($"  Decision: {d.Outcome}{(d.ApproverRole is null ? "" : $" → {d.ApproverRole}")}. {d.Reason}");
        Console.WriteLine();
    }
}
