using System.Security;
using System.Text;

namespace OnlineExaminationSystemAPI.Services
{
    /// <summary>
    /// Shared tabular export helper producing Excel SpreadsheetML (.xls), simple PDF, or CSV bytes.
    /// </summary>
    public static class ReportExportHelper
    {
        public static (byte[] Content, string ContentType, string FileName) BuildExport(
            string title,
            string sheetName,
            string filePrefix,
            string[] cols,
            List<string[]> rows,
            string format)
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd");

            if (string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
            {
                return (
                    BuildSimplePdf(title, cols, rows),
                    "application/pdf",
                    $"{filePrefix}-{stamp}.pdf"
                );
            }

            if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            {
                var csvSb = new StringBuilder();
                csvSb.AppendLine(string.Join(",", cols.Select(CsvEscape)));
                foreach (var r in rows) csvSb.AppendLine(string.Join(",", r.Select(CsvEscape)));
                return (
                    Encoding.UTF8.GetBytes(csvSb.ToString()),
                    "text/csv",
                    $"{filePrefix}-{stamp}.csv"
                );
            }

            var xls = new StringBuilder();
            xls.AppendLine("<?xml version=\"1.0\"?>");
            xls.AppendLine("<?mso-application progid=\"Excel.Sheet\"?>");
            xls.AppendLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">");
            xls.AppendLine("<Styles><Style ss:ID=\"Header\"><Font ss:Bold=\"1\"/><Interior ss:Color=\"#F7EFE4\" ss:Pattern=\"Solid\"/></Style></Styles>");
            xls.AppendLine($"<Worksheet ss:Name=\"{XmlEscape(sheetName)}\"><Table>");
            xls.Append("<Row>");
            foreach (var c in cols) xls.Append($"<Cell ss:StyleID=\"Header\"><Data ss:Type=\"String\">{XmlEscape(c)}</Data></Cell>");
            xls.AppendLine("</Row>");
            foreach (var r in rows)
            {
                xls.Append("<Row>");
                foreach (var val in r) xls.Append($"<Cell><Data ss:Type=\"String\">{XmlEscape(val)}</Data></Cell>");
                xls.AppendLine("</Row>");
            }
            xls.AppendLine("</Table></Worksheet></Workbook>");

            return (
                Encoding.UTF8.GetBytes(xls.ToString()),
                "application/vnd.ms-excel",
                $"{filePrefix}-{stamp}.xls"
            );
        }

        private static string CsvEscape(string s) => $"\"{s.Replace("\"", "\"\"")}\"";
        private static string XmlEscape(string s) => SecurityElement.Escape(s) ?? "";

        private static byte[] BuildSimplePdf(string title, string[] cols, List<string[]> rows)
        {
            var lines = new List<string>
            {
                $"{title} - Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC",
                string.Join(" | ", cols),
                new string('-', 95)
            };
            foreach (var r in rows.Take(45))
            {
                var line = string.Join(" | ", r.Select(v => v.Length > 24 ? v[..21] + "..." : v));
                lines.Add(line.Length > 105 ? line[..102] + "..." : line);
            }
            if (rows.Count > 45) lines.Add($"... and {rows.Count - 45} more rows (export Excel for full dataset).");

            var streamSb = new StringBuilder();
            streamSb.AppendLine("BT");
            streamSb.AppendLine("/F1 10 Tf");
            int y = 760;
            foreach (var l in lines)
            {
                var safe = l.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
                streamSb.AppendLine($"1 0 0 1 36 {y} Tm ({safe}) Tj");
                y -= 14;
                if (y < 40) break;
            }
            streamSb.AppendLine("ET");
            var streamBytes = Encoding.ASCII.GetBytes(streamSb.ToString());

            using var ms = new MemoryStream();
            void WriteStr(string s) => ms.Write(Encoding.ASCII.GetBytes(s));
            var offsets = new List<long>();

            WriteStr("%PDF-1.4\n");
            offsets.Add(ms.Position); WriteStr("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            offsets.Add(ms.Position); WriteStr("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
            offsets.Add(ms.Position); WriteStr("3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>\nendobj\n");
            offsets.Add(ms.Position); WriteStr($"4 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n");
            ms.Write(streamBytes);
            WriteStr("\nendstream\nendobj\n");
            offsets.Add(ms.Position); WriteStr("5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>\nendobj\n");

            long xrefPos = ms.Position;
            WriteStr($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
            foreach (var off in offsets) WriteStr($"{off:D10} 00000 n \n");
            WriteStr($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF");
            return ms.ToArray();
        }
    }
}
