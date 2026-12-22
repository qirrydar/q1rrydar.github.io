using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private static readonly string[] OutputTitles = { "Дата", "Время", "Название", "Элемент", "С в образце",
        "Размерность", "СКО", "ОСКО, %", "С в пробе", "Размерность", "Метод", "Методика", "Калибровка",
        "Параллельные определения", "ID источника" };

    private static object[] OutputValues(Measurement r)
    {
        return new object[] {
            r.Timestamp.HasValue ? r.Timestamp.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : "",
            r.Timestamp.HasValue ? r.Timestamp.Value.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture) : "",
            r.Name, r.Element, r.Get("Conc"), r.Get("Razm"), r.Get("SKO"), r.Get("RSKO"),
            r.Get("ProbaConc"), r.Get("ProbaRazm"), r.Get("Method"), r.Get("Procedure"),
            r.Get("Calibration"), r.Get("Replicates"), ExternalId(r) };
    }

    private Measurement[] OutputRows()
    {
        if (!grid.EndEdit()) return null;
        var rows = grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow && r.Visible).ToArray();
        if (rows.Length == 0) throw new InvalidOperationException("В выборке нет строк.");
        int count = rows.Count(r => r.Selected);
        if (count > 0 && count < rows.Length)
        {
            var answer = MessageBox.Show(this, "Вывести только выделенные строки (" + count + ")?\n" +
                "«Нет» — вся текущая выборка (" + rows.Length + ").", "Дежурная таблица",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer == DialogResult.Cancel) return null;
            if (answer == DialogResult.Yes) rows = rows.Where(r => r.Selected).ToArray();
        }
        var values = viewingSource ? file.SourceRows : file.Session.View().ToDictionary(r => r.Id);
        return rows.Select(r => values[(int)r.Cells[0].Value]).ToArray();
    }

    private string OutputMode { get { return viewingSource ? "Исходные значения" : "Мои правки"; } }

    private void ExportJournal()
    {
        var rows = OutputRows();
        if (rows == null) return;
        using (var dialog = new SaveFileDialog { Filter = "Книга Excel (*.xlsx)|*.xlsx", DefaultExt = "xlsx",
            FileName = "KvantMirror-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".xlsx", RestoreDirectory = true,
            Title = "Сохранить копию · " + OutputMode })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string name = dialog.FileName;
            if (!String.Equals(Path.GetExtension(name), ".xlsx", StringComparison.OrdinalIgnoreCase) || File.Exists(name))
                throw new IOException("Выберите новое имя с расширением .xlsx. Существующие файлы сохраняются.");
            string temp = name + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    WriteJournal(stream, rows, OutputMode);
                File.Move(temp, name);
                status.Text = "Excel · Строк " + rows.Length + " · " + Path.GetFileName(name);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    private const string JournalXml = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string JournalRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

    private static PackagePart JournalPart(Package book, string name, string kind)
    {
        return book.CreatePart(new Uri("/xl/" + name + ".xml", UriKind.Relative),
            "application/vnd.openxmlformats-officedocument.spreadsheetml." + kind + "+xml", CompressionOption.Normal);
    }

    private static void WriteJournal(Stream stream, Measurement[] rows, string mode)
    {
        int n = rows.All(r => ExternalId(r).Length > 0) ? 15 :
            rows.Any(r => !String.IsNullOrEmpty((string)r.Get("Replicates"))) ? 14 : 13;
        using (var book = Package.Open(stream, FileMode.Create, FileAccess.ReadWrite))
        {
            var main = JournalPart(book, "workbook", "sheet.main");
            var sheet = JournalPart(book, "worksheets/sheet1", "worksheet");
            book.CreateRelationship(main.Uri, TargetMode.Internal, JournalRel + "officeDocument");
            main.CreateRelationship(sheet.Uri, TargetMode.Internal, JournalRel + "worksheet", "sheet1");
            using (var output = main.GetStream(FileMode.Create, FileAccess.Write))
            using (var w = XmlWriter.Create(output))
            {
                w.WriteStartElement("workbook", JournalXml);
                w.WriteStartElement("sheets", JournalXml);
                w.WriteStartElement("sheet", JournalXml);
                w.WriteAttributeString("name", "Копия · " + mode);
                w.WriteAttributeString("sheetId", "1");
                w.WriteAttributeString("r", "id", JournalRel.TrimEnd('/'), "sheet1");
            }
            using (var output = sheet.GetStream(FileMode.Create, FileAccess.Write))
            using (var w = XmlWriter.Create(output, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize }))
            {
                w.WriteStartElement("worksheet", JournalXml);
                w.WriteRaw("<sheetViews><sheetView workbookViewId='0'><pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews>");
                w.WriteRaw("<cols><col min='1' max='2' width='18' customWidth='1'/><col min='3' max='3' width='32' customWidth='1'/>" +
                    "<col min='4' max='11' width='18' customWidth='1'/><col min='12' max='15' width='32' customWidth='1'/></cols>");
                for (int i = 0; i <= rows.Length; i++)
                {
                    if (i == 0) w.WriteStartElement("sheetData", JournalXml);
                    object[] values = i == 0 ? OutputTitles : OutputValues(rows[i - 1]);
                    string number = (i + 1).ToString(CultureInfo.InvariantCulture);
                    w.WriteStartElement("row", JournalXml);
                    w.WriteAttributeString("r", number);
                    for (int j = 0; j < n; j++)
                    {
                        object value = values[j];
                        if (value == null || String.Empty.Equals(value)) continue;
                        w.WriteStartElement("c", JournalXml);
                        w.WriteAttributeString("r", ((char)('A' + j)) + number);
                        if (value is double)
                            w.WriteElementString("v", JournalXml, ((double)value).ToString("R", CultureInfo.InvariantCulture));
                        else
                        {
                            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
                            if (text.Length > 32767) throw new InvalidDataException("Слишком длинный текст для Excel в строке " + number + ".");
                            // Inline text stays literal, including names starting with an equals sign.
                            w.WriteAttributeString("t", "inlineStr");
                            w.WriteStartElement("is", JournalXml);
                            w.WriteStartElement("t", JournalXml);
                            w.WriteAttributeString("xml", "space", null, "preserve");
                            w.WriteString(text);
                            w.WriteEndElement();
                            w.WriteEndElement();
                        }
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                }
                w.WriteEndElement();
                w.WriteStartElement("autoFilter", JournalXml);
                w.WriteAttributeString("ref", "A1:" + (char)('A' + n - 1) + (rows.Length + 1).ToString(CultureInfo.InvariantCulture));
                w.WriteEndElement();
                w.WriteRaw("<pageSetup orientation='landscape'/>");
            }
        }
    }

    private void PrintJournal()
    {
        var rows = OutputRows();
        if (rows == null) return;
        using (var document = new PrintDocument())
        using (var preview = new PrintPreviewDialog { Width = 980, Height = 720, UseAntiAlias = true })
        using (var regular = new Font("Arial", 8))
        using (var bold = new Font("Arial", 8, FontStyle.Bold))
        {
            if (!document.PrinterSettings.IsValid) throw new InvalidOperationException("Выберите принтер в Windows или сохраните таблицу через Excel.");
            document.DocumentName = "Дежурная таблица · Копия · " + OutputMode;
            document.DefaultPageSettings.Landscape = true;
            document.DefaultPageSettings.Margins = new Margins(45, 45, 45, 45);
            int next = 0, page = 0;
            document.BeginPrint += delegate { next = page = 0; };
            document.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                var g = e.Graphics;
                var area = e.MarginBounds;
                g.DrawString(document.DocumentName + "     ·     Строк " + rows.Length + "     ·     Стр. " + (++page),
                    bold, Brushes.Black, area.Left, area.Top);
                float y = area.Top + 25;
                int[] weights = { 7, 7, 13, 6, 8, 7, 7, 7, 8, 7, 7, 12, 12 };
                float[] widths = weights.Select(v => v * (float)area.Width / weights.Sum()).ToArray();
                int start = next;
                for (bool header = true; header || next < rows.Length; header = false)
                {
                    string[] cells = header ? OutputTitles : OutputValues(rows[next]).Select(FormatValue).ToArray();
                    var font = header ? bold : regular;
                    float h = widths.Select((v, i) => g.MeasureString(cells[i], font, (int)v - 6).Height).Max() + 7;
                    string detail = header ? "" : cells[13];
                    if (detail.Length > 0) detail = "Параллельные определения    " + detail.Replace(";", "    ");
                    float extra = detail.Length == 0 ? 0 : g.MeasureString(detail, regular, area.Width - 6).Height + 6;
                    if (y + h + extra > area.Bottom)
                    {
                        if (next == start) throw new InvalidOperationException("Строка не помещается на странице. Выберите больший формат или сохраните книгу Excel.");
                        e.HasMorePages = true;
                        return;
                    }
                    float x = area.Left;
                    for (int i = 0; i < widths.Length; i++)
                    {
                        if (header) g.FillRectangle(Brushes.Gainsboro, x, y, widths[i], h);
                        g.DrawRectangle(Pens.Gray, x, y, widths[i], h);
                        g.DrawString(cells[i], font, Brushes.Black, new RectangleF(x + 3, y + 3, widths[i] - 6, h - 4));
                        x += widths[i];
                    }
                    y += h;
                    if (extra > 0)
                    {
                        g.DrawRectangle(Pens.Gray, area.Left, y, area.Width, extra);
                        g.DrawString(detail, regular, Brushes.Black, new RectangleF(area.Left + 3, y + 3, area.Width - 6, extra - 4));
                        y += extra;
                    }
                    if (!header) next++;
                }
            };
            preview.Document = document;
            preview.ShowDialog(this);
        }
    }

#if CHECK
    private static void CheckJournalOutput()
    {
        var sample = new Measurement(1, new Dictionary<string, object> {
            { "DT", new DateTime(2026, 4, 2, 9, 11, 47) }, { "Name", "=1+2 & <A>" }, { "Element", "Pb" },
            { "Conc", 0.099833333333333329 }, { "Razm", "мг/л" }, { "ProbaRazm", "мг" },
            { "Method", "Абсорбция" }, { "Procedure", "Контроль" }, { "Calibration", "А" },
            { "Replicates", "0.0964;0.0988;0.1043" }, { MirrorSource.SourceKey, "id:101" }
        });
        using (var stream = new MemoryStream())
        {
            WriteJournal(stream, new[] { sample }, "Мои правки");
            var table = ExcelExport.Read(stream.ToArray(), null, null);
            string[] fields;
            var row = new ExportMap(table, 0).Parse(table, out fields).Single();
            Require(row.Name == sample.Name && row.Timestamp == sample.Timestamp && ExternalId(row) == "101" &&
                Equals(row.Get("Conc"), sample.Get("Conc")) && Equals(row.Get("ProbaRazm"), "мг") &&
                table.Rows[1].Cell(13) == (string)sample.Get("Replicates"), "journal XLSX round trip");
        }
    }
#endif
}
