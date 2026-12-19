using System.Globalization;
using System.Text;

namespace Peyhum.Ap.Cli;

/// <summary>
/// A tiny one-page PDF writer for the sample invoices: text in Helvetica and straight lines.
/// It exists so the samples need no third-party PDF library.
/// </summary>
internal sealed class PdfWriter
{
    private static readonly Encoding Latin1 = Encoding.Latin1;
    private readonly StringBuilder _content = new();

    public PdfWriter Text(double x, double y, string text, double size = 10, bool bold = false)
    {
        var escaped = text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        _content.Append(CultureInfo.InvariantCulture,
            $"BT /{(bold ? "F2" : "F1")} {size:0.##} Tf {x:0.##} {y:0.##} Td ({escaped}) Tj ET\n");
        return this;
    }

    /// <summary>Right-aligned text, using an approximate Helvetica width so amounts line up.</summary>
    public PdfWriter TextRight(double right, double y, string text, double size = 10, bool bold = false) =>
        Text(right - text.Length * size * 0.53, y, text, size, bold);

    public PdfWriter Line(double x1, double y1, double x2, double y2)
    {
        _content.Append(CultureInfo.InvariantCulture, $"{x1:0.##} {y1:0.##} m {x2:0.##} {y2:0.##} l S\n");
        return this;
    }

    public byte[] ToBytes()
    {
        var stream = Latin1.GetBytes(_content.ToString());
        var objects = new List<byte[]>
        {
            Latin1.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Latin1.GetBytes("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
            Latin1.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R " +
                            "/Resources << /Font << /F1 5 0 R /F2 6 0 R >> >> >>"),
            Latin1.GetBytes($"<< /Length {stream.Length} >>\nstream\n").Concat(stream).Concat(Latin1.GetBytes("\nendstream")).ToArray(),
            Latin1.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
            Latin1.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"),
        };

        using var output = new MemoryStream();
        void Write(string s) => output.Write(Latin1.GetBytes(s));

        Write("%PDF-1.4\n");
        var offsets = new List<long>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(output.Position);
            Write($"{i + 1} 0 obj\n");
            output.Write(objects[i]);
            Write("\nendobj\n");
        }

        var xref = output.Position;
        Write($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Write($"{offset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return output.ToArray();
    }
}
