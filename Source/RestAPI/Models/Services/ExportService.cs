using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using iTextSharp.text;
using iTextSharp.text.pdf;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using RestAPI.Models.Data;
using Sheet = RestAPI.Models.Table;
using Color = System.Drawing.Color;

namespace RestAPI.Models.Services
{
    public static class ExportService
    {
        static bool Money(string s) => s.ToLowerInvariant() is "оклад" or "премия" or "премия_за_разработку" or "итого";
        static bool Integer(string s) => s is "код_отдела" or "код_сотрудника" or "Договоры" or "Организации" or "Отдел" or "Код";
        static object Value(string key, string text) => Money(key) ? decimal.Parse(text, CultureInfo.InvariantCulture)
            : Integer(key) ? int.Parse(text) : text;
        static string Key(Sheet s) => s.Name.ToLowerInvariant();

        public static byte[] Json(List<Sheet> sheets) =>
            JsonSerializer.SerializeToUtf8Bytes(sheets.ToDictionary(Key,
                s => s.Rows.Select(r => s.Headers.Zip(r).ToDictionary(p => p.First, p => Value(p.First, p.Second)))),
                new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

        public static byte[] Xml(List<Sheet> sheets)
        {
            string[] names = ["сотрудник", "договор", "поставка", "организация"];
            var root = new XElement("данные", sheets.Select((s, i) => new XElement(Key(s), s.Rows.Select(row =>
                new XElement(names[i], s.Headers.Zip(row).Select(p => new XElement(p.First, p.Second)))))));
            using var output = new MemoryStream();
            new XDocument(root).Save(output);
            return output.ToArray();
        }
        public static byte[] Csv(Sheet sheet)
        {
            static string Row(string[] cells) => string.Join(",", cells.Select(c => "\"" + c.Replace("\"", "\"\"") + "\""));
            var result = new StringBuilder("\uFEFF").AppendLine(Row(sheet.Headers));
            foreach (var row in sheet.Rows) result.AppendLine(Row(row));
            return Encoding.UTF8.GetBytes(result.ToString());
        }
        public static byte[] Excel(IEnumerable<Sheet> sheets)
        {
            using var p = new ExcelPackage();
            foreach (var s in sheets)
            {
                var w = p.Workbook.Worksheets.Add(s.Name);
                for (int j = 0; j < s.Headers.Length; j++)
                {
                    string key = s.Headers[j];
                    w.Cells[1, j + 1].Value = key;
                    for (int i = 0; i < s.Rows.Count; i++)
                    {
                        var value = s.Rows[i][j];
                        var cell = w.Cells[i + 2, j + 1];
                        if ((key is "дата_заключения" or "срок_исполнения" or "Дата") && value != "")
                        {
                            cell.Value = DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                            cell.Style.Numberformat.Format = "dd.mm.yyyy";
                        }
                        else cell.Value = Value(key, value);
                        if (Money(key)) cell.Style.Numberformat.Format = "#,##0.00 \"₽\"";
                    }
                }
                var head = w.Cells[1, 1, 1, s.Headers.Length].Style;
                head.Fill.PatternType = ExcelFillStyle.Solid;
                head.Fill.BackgroundColor.SetColor(Color.FromArgb(36, 65, 91));
                head.Font.Color.SetColor(Color.White);
                head.Font.Bold = true;
                w.View.FreezePanes(2, 1);
                w.Cells[w.Dimension.Address].AutoFilter = true;
                w.Cells[w.Dimension.Address].AutoFitColumns(15, 68);
                if (s.Total != "") w.Cells[s.Rows.Count + 3, 1].Value = s.Total;
            }
            return p.GetAsByteArray();
        }
        public static byte[] Pdf(Overview data, int index)
        {
            using var output = new MemoryStream();
            using var fontData = new MemoryStream();
            using (var resource = Bootstrap.Open("DejaVuSans.ttf")) resource.CopyTo(fontData);
            var face = BaseFont.CreateFont("DejaVuSans.ttf", BaseFont.IDENTITY_H, true, false, fontData.ToArray(), null);
            Font font = new(face, 9);
            Font ink = new(face, 10, 0, new BaseColor(35, 71, 99));
            var doc = new Document(PageSize.A4.Rotate(), 36, 36, 32, 32);
            var writer = PdfWriter.GetInstance(doc, output);
            writer.CloseStream = false;
            doc.Open();
            var report = data.Reports[index];
            doc.Add(new Paragraph("НПП  /  Новые аналитические системы                                     " + DateTime.Today.ToString("dd.MM.yyyy"), ink));
            doc.Add(new Paragraph(report.Name, new Font(face, 19)) { SpacingAfter = 14 });
            var table = new PdfPTable(report.Headers.Length) { WidthPercentage = 100, HeaderRows = 1, SplitLate = false };
            float[][] widths = [[27, 28, 11, 11, 11, 12], [50, 23, 27], [9, 17, 11, 19, 18, 26], [10, 34, 14, 42], [17, 39, 22, 22]];
            table.SetWidths(widths[index]);
            void Cell(string text, bool header, bool right = false)
            {
                var cell = new PdfPCell(new Phrase(text, header ? ink : font))
                {
                    Padding = 6,
                    BorderColor = new BaseColor(201, 211, 219),
                    HorizontalAlignment = right ? 2 : 0
                };
                if (header) cell.BackgroundColor = new BaseColor(228, 237, 245);
                table.AddCell(cell);
            }
            foreach (var s in report.Headers) Cell(s, true);
            foreach (var row in report.Rows)
                for (int i = 0; i < row.Length; i++) Cell(Money(report.Headers[i]) ? decimal.Parse(row[i], CultureInfo.InvariantCulture).ToString("N2") : row[i],
                        false, Money(report.Headers[i]) || Integer(report.Headers[i]));
            doc.Add(table);
            doc.Add(new Paragraph(report.Total, ink) { SpacingBefore = 9, SpacingAfter = 16 });
            var chart = data.Charts[index == 1 ? 1 : index == 2 ? 2 : 0];
            if (chart.Values.Length != 0 && chart.Values.Max() > 0)
            {
                doc.Add(new Paragraph(chart.Title + "   /   " + chart.Unit, ink) { SpacingAfter = 8 });
                var plot = new PdfPTable(3) { WidthPercentage = 100 };
                plot.SetWidths(new float[] { 30, 61, 9 });
                for (int i = 0; i < chart.Values.Length; i++)
                {
                    var val = chart.Values[i];
                    float ratio = (float)(val / chart.Values.Max());
                    plot.AddCell(new PdfPCell(new Phrase(chart.Labels[i], font)) { Border = 0, Padding = 4 });
                    var bar = new PdfPTable(2);
                    bar.SetWidths(new[] { Math.Max(ratio, 0.0001f), Math.Max(1 - ratio, 0.0001f) });
                    bar.AddCell(new PdfPCell() { BackgroundColor = val > 0 ? new BaseColor(56, 112, 151) : new BaseColor(255, 255, 255), FixedHeight = 9, Border = 0 });
                    bar.AddCell(new PdfPCell() { Border = 0, FixedHeight = 9 });
                    plot.AddCell(new PdfPCell(bar) { Padding = 5, Border = 0 });
                    plot.AddCell(new PdfPCell(new Phrase(val.ToString("0.##"), font)) { Border = 0, Padding = 4 });
                }
                doc.Add(plot);
            }
            doc.Close();
            return output.ToArray();
        }
    }
}
