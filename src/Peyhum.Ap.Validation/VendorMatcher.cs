using Peyhum.Ap.Core;

namespace Peyhum.Ap.Validation;

/// <summary>Finds the invoice's vendor in the vendor master: by tax number first, then by name.</summary>
public static class VendorMatcher
{
    public static Vendor? Find(Invoice invoice, IReadOnlyList<Vendor> vendors)
    {
        if (invoice.VendorTaxNumber is { Length: > 0 } taxNumber)
        {
            var key = Normalize.TaxNumber(taxNumber);
            var byTax = vendors.FirstOrDefault(v => v.TaxNumber is not null && Normalize.TaxNumber(v.TaxNumber) == key);
            if (byTax is not null) return byTax;
        }

        var name = Normalize.CompanyName(invoice.VendorName);
        return vendors.FirstOrDefault(v =>
            Normalize.CompanyName(v.Name) == name ||
            v.Aliases.Any(a => Normalize.CompanyName(a) == name));
    }
}
