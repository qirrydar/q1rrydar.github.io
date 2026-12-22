using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private static int ReportColumn(string[] headers, params string[] aliases)
    {
        var matches = Enumerable.Range(0, headers.Length)
            .Where(i => aliases.Contains(headers[i].Trim(), StringComparer.OrdinalIgnoreCase)).ToArray();
        if (matches.Length > 1) throw new FormatException("Два столбца для поля «" + aliases[0] + "».");
        return matches.Length == 0 ? -1 : matches[0];
    }

    private static Dictionary<int,double[]> ReadSeriesReport(ExportTable table, IEnumerable<Measurement> source)
    {
        if (table.Rows.Count < 2) throw new FormatException("Нужны заголовки и строки определений.");
        var h = table.Rows[0].Cells;
        int id = ReportColumn(h, "FreeMeasure_ID", "ID источника", "ID измерения", "ID");
        int ord = ReportColumn(h, "N", "№", "Ord", "Номер определения");
        int conc = ReportColumn(h, "Концентрация", "Conc");
        int date = ReportColumn(h, "Дата", "DT", "Дата и время");
        int time = ReportColumn(h, "Время", "Time");
        int name = ReportColumn(h, "Название", "Name");
        int element = ReportColumn(h, "Элемент", "Element");
        int unit = ReportColumn(h, "Размерность", "Razm");
        if (ord < 0 || conc < 0 || (id < 0 && (date < 0 || name < 0 || element < 0)))
            throw new FormatException("Нужны N и Концентрация. Для связи укажите ID источника либо дату со временем, название и элемент.");
        var records = source.ToArray();
        var byId = records.Where(r => ExternalId(r) != "").ToLookup(ExternalId);
        var bySample = records.ToLookup(r => new { Stamp = r.Timestamp, Name = r.Name, Element = r.Element });
        var groups = new Dictionary<int,SortedDictionary<int,double>>();
        foreach (var line in table.Rows.Skip(1))
        {
            string at = "Строка " + line.Number + ". ";
            if (line.Invalid.Count != 0 || line.Cells.Skip(h.Length).Any(s => !String.IsNullOrWhiteSpace(s)))
                throw new FormatException(at + "Проверьте формулы, ошибки и число полей.");
            Func<int,string> cell = i => i < 0 ? "" : line.Cell(i).Trim();
            Func<int,string> stamp = i => line.Numeric.Contains(i) ? ExcelExport.Date(cell(i), table.Date1904, i == time) : cell(i);
            DateTime? dt = date < 0 ? null : (DateTime?)MirrorSource.ParseDate(stamp(date), stamp(time));
            var key = cell(id);
            if (key == "" && (!dt.HasValue || cell(name) == "" || cell(element) == ""))
                throw new FormatException(at + "Не хватает сведений для связи с образцом.");
            var matches = (key != "" ? byId[key] : bySample[new { Stamp = dt, Name = cell(name), Element = cell(element) }])
                .Where(r => (!dt.HasValue || dt == r.Timestamp) && (name < 0 || cell(name) == r.Name) &&
                    (element < 0 || cell(element) == r.Element) && (unit < 0 || cell(unit) == (string)r.Get("Razm"))).ToArray();
            if (matches.Length != 1) throw new FormatException(at + (matches.Length == 0 ?
                "Нет совпадения с исходной таблицей. Проверьте время, единицы и название." :
                "Совпало несколько образцов. Укажите ID источника или вставьте серию вручную."));
            int row = matches[0].Id, n;
            if (!groups.ContainsKey(row)) groups.Add(row, new SortedDictionary<int,double>());
            if (!Int32.TryParse(cell(ord), out n) || n < 1 || groups[row].ContainsKey(n))
                throw new FormatException(at + "Неверный или повторный номер определения.");
            groups[row].Add(n, JournalMath.Number(cell(conc)));
        }
        foreach (var group in groups.Values)
            if (group.Keys.Last() != group.Count) throw new FormatException("В серии пропуск. Нумерация должна начинаться с 1.");
        return groups.ToDictionary(p => p.Key, p => p.Value.Values.ToArray());
    }

    private void LoadSeriesReport(int mode)
    {
        RequireLocal();
        ExportTable table;
        if (mode == 1) table = ExcelSelection.Active(true);
        else if (mode == 2) table = ExportTable.FromText(Clipboard.GetText());
        else using (var dialog = new OpenFileDialog { Filter = "Отчёт определений|*.xlsx;*.csv;*.tsv;*.txt", RestoreDirectory = true })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            table = ExportTable.Open(dialog.FileName, ExportTable.Snapshot(dialog.FileName), null, names => ImportPreview.ChooseSheet(this,names));
        }
        if (table == null) return;
        var groups = ReadSeriesReport(table,file.SourceRows.Values);
        var updated = new Dictionary<int,Measurement>();
        int replaced = 0;
        foreach (var entry in groups)
        {
            var row = file.Session.GetRow(entry.Key);
            var original = file.SourceRows[entry.Key];
            if (row == null || row.Element != original.Element || !Equals(row.Get("Razm"),original.Get("Razm")))
                throw new InvalidOperationException("Проба удалена или изменены элемент либо размерность. Проверьте «" + original.Name + "».");
            if (Equals(row.Get("Replicates"),JournalMath.Encode(entry.Value))) continue;
            if (row.Get("Replicates") != null) replaced++;
            updated.Add(row.Id,JournalMath.Series(row,entry.Value));
        }
        if (updated.Count == 0) { MessageBox.Show(this,"Все серии уже совпадают."); return; }
        var preview = String.Join("\n",updated.Values.Take(6).Select(r => r.Name + "  " + r.Element +
            "  •  n = " + groups[r.Id].Length + "  •  ОСКО " + FormatValue(r.Get("RSKO"))));
        if (MessageBox.Show(this,"Изменится строк — " + updated.Count + ", из них с заменой серии — " + replaced +
            ". Учитываются также строки вне фильтра.\n" + preview +
            "\n\nПересчитать локальные итоги этих строк, включая ручные правки? Исходные данные сохранятся.",
            "Загрузка определений",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        file.Session.Transform(updated.Keys, r => updated[r.Id], "Загрузка отчёта параллельных определений");
        SetView(false);
        status.Text = "Загружено серий — " + updated.Count + " · Ctrl+S сохранить · Ctrl+Z отменить";
    }
}
