using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using Kvant.Editor;

internal sealed class ExportLine
{
    internal long Number;
    internal string[] Cells;
    internal readonly HashSet<int> Numeric = new HashSet<int>();
    internal readonly HashSet<int> Invalid = new HashSet<int>();

    internal string Cell(int i) { return i < Cells.Length ? Cells[i] : ""; }
}

internal sealed class ExportTable
{
    internal KvantBridge.SeriesReader Series;
    internal string Sheet;
    internal bool Date1904;
    internal readonly List<ExportLine> Rows = new List<ExportLine>();

    internal void Add(ExportLine line)
    {
        if (line.Cells.All(String.IsNullOrWhiteSpace)) return;
        if (line.Cells.Length > 256 || Rows.Count >= 50000)
            throw new InvalidDataException("Выберите до 50 000 строк и до 256 столбцов.");
        Rows.Add(line);
    }

    internal static byte[] Snapshot(string path)
    {
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (stream.Length > 16 * 1024 * 1024) throw new InvalidDataException("Файл больше 16 МБ.");
            byte[] data = new byte[stream.Length];
            int pos = 0;
            while (pos < data.Length)
            {
                int count = stream.Read(data, pos, data.Length - pos);
                if (count == 0) throw new EndOfStreamException();
                pos += count;
            }
            return data;
        }
    }

    internal static ExportTable Open(string path, byte[] bytes, string sheet, Func<string[],string> choose)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".xlsx") return ExcelExport.Read(bytes, sheet, choose);
        if (ext != ".txt" && ext != ".csv" && ext != ".tsv")
            throw new InvalidDataException("Сохраните выгрузку как XLSX, CSV, TSV или TXT либо вставьте диапазон из буфера.");
        using (var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true))
        {
            string text;
            try { text = reader.ReadToEnd(); }
            catch (DecoderFallbackException) { text = Encoding.GetEncoding(1251).GetString(bytes); }
            return FromText(text);
        }
    }

    internal static ExportTable FromText(string text)
    {
        var table = new ExportTable();
        text = text.TrimStart('\uFEFF');
        string[] sample = text.Split(new[] { '\r', '\n' }, 80).Take(79).ToArray();
        string header = sample.FirstOrDefault(s => s.Contains("\t") || s.Contains(";") || s.Count(c => c == ',') >= 3) ?? "";
        using (var parser = new TextFieldParser(new StringReader(text)))
        {
            parser.SetDelimiters(header.Contains("\t") ? "\t" : header.Contains(";") ? ";" : ",");
            parser.TrimWhiteSpace = false;
            parser.HasFieldsEnclosedInQuotes = true;
            try
            {
                while (!parser.EndOfData)
                {
                    long number = parser.LineNumber;
                    string[] cells = parser.ReadFields();
                    if (cells != null) table.Add(new ExportLine { Number = number, Cells = cells });
                }
            }
            catch (MalformedLineException ex)
            {
                throw new FormatException("Строка " + ex.LineNumber + ". Проверьте разделители и кавычки.");
            }
        }
        return table;
    }

    internal int GuessHeader()
    {
        if (Rows.Count < 2) throw new FormatException("Выберите заголовки и хотя бы одну строку измерений.");
        return Enumerable.Range(0, Math.Min(40, Rows.Count - 1))
            .OrderByDescending(i => Rows[i].Cells.Select(MirrorSource.GuessField).Distinct().Count(s => s != ""))
            .First();
    }
}

// Associate by physical column index; never silently reapply a manual choice to a different layout.
internal sealed class ExportMap
{
    internal readonly string Sheet;
    private readonly string[] original;
    private readonly bool date1904;
    internal readonly int Header;
    internal readonly string[] Fields;

    internal void WriteLayout(BinaryWriter writer)
    {
        if (Header < 0) throw new InvalidOperationException("Для наблюдения нужны заголовки.");
        writer.Write(Sheet ?? "");
        writer.Write(date1904);
        writer.Write(Header);
        writer.Write(Fields.Length);
        for (int i = 0; i < Fields.Length; i++)
        {
            writer.Write(original[i]);
            writer.Write(Fields[i] ?? "");
        }
    }

    internal ExportMap(BinaryReader reader)
    {
        string sheet = reader.ReadString();
        Sheet = sheet == "" ? null : sheet;
        date1904 = reader.ReadBoolean();
        Header = reader.ReadInt32();
        int n = reader.ReadInt32();
        if (Header < 0 || Header >= 50000 || n < 4 || n > 256)
            throw new InvalidDataException("Проверьте настройку наблюдения.");
        Fields = new string[n];
        original = new string[n];
        for (int i = 0; i < n; i++)
        {
            original[i] = reader.ReadString();
            Fields[i] = reader.ReadString();
        }
    }

    internal ExportMap(ExportTable table, int header)
    {
        Header = header;
        Sheet = table.Sheet;
        date1904 = table.Date1904;
        original = header < 0 ? Enumerable.Repeat("", table.Rows.Max(r => r.Cells.Length)).ToArray() :
            table.Rows[header].Cells;
        Fields = original.Select(MirrorSource.GuessField).ToArray();
        // Only the mirror's own clipboard layout has an optional, empty ID column.
        int id = Array.IndexOf(original, "ID источника");
        if (id >= 0 && id + 1 < original.Length && original[id + 1] == "Состояние" &&
            table.Rows.Skip(header + 1).All(r => String.IsNullOrWhiteSpace(r.Cell(id)) && !r.Invalid.Contains(id)))
            Fields[id] = "";
        // КВАНТ repeats the same heading after each concentration.
        for (int i = 1; i < original.Length; i++)
            if (String.Equals(original[i].Trim(), "Размерность", StringComparison.OrdinalIgnoreCase))
            {
                if (Fields[i-1] == "Conc") Fields[i] = "Razm";
                if (Fields[i-1] == "ProbaConc") Fields[i] = "ProbaRazm";
            }
    }

    internal IList<Measurement> Parse(ExportTable table, out string[] supplied)
    {
        if (table.Sheet != Sheet || table.Date1904 != date1904 || table.Rows.Count <= Header + 1 ||
            (Header >= 0 && !table.Rows[Header].Cells.SequenceEqual(original)))
            throw new FormatException("Изменились заголовки или лист пуст. Повторно выберите выгрузку.");
        var rows = MirrorSource.ParseData(Fields, Data(table), out supplied);
        if (table.Series != null) table.Series.Attach(rows,ref supplied);
        return rows;
    }

    private IEnumerable<ExportLine> Data(ExportTable table)
    {
        foreach (var row in table.Rows.Skip(Header + 1))
        {
            if ((Sheet == null && row.Cells.Length != Fields.Length) ||
                row.Cells.Skip(Fields.Length).Any(s => !String.IsNullOrWhiteSpace(s)))
                throw new FormatException("Строка " + row.Number + ". Число столбцов отличается от заголовка.");
            string[] cells = new string[Fields.Length];
            for (int i = 0; i < Fields.Length; i++)
            {
                if (Fields[i] == "") continue;
                if (row.Invalid.Contains(i) || (Header >= 0 && table.Rows[Header].Invalid.Contains(i)))
                    throw new FormatException("Строка " + row.Number + ", " + Fields[i] + ". Нужны значения без формул и ошибок.");
                cells[i] = row.Cell(i);
                if (row.Numeric.Contains(i) && (Fields[i] == "DT" || Fields[i] == "Time"))
                {
                    try { cells[i] = ExcelExport.Date(cells[i], date1904, Fields[i] == "Time"); }
                    catch (Exception ex) { throw new FormatException("Строка " + row.Number + ". " + ex.Message); }
                }
            }
            if (cells.All(String.IsNullOrWhiteSpace))
                throw new FormatException("Строка " + row.Number + ". Нет данных в выбранных столбцах.");
            yield return new ExportLine { Number = row.Number, Cells = cells };
        }
    }
}
