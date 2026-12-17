using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

// Read the saved workbook, without starting Office or evaluating workbook code.
internal static class ExcelExport
{
    private static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
    private const int MaxCharacters = 16 * 1024 * 1024;

    private static PackagePart Part(Package book, PackageRelationship link)
    {
        if (link.TargetMode != TargetMode.Internal)
            throw new InvalidDataException("Ссылка на внешний файл в книге Excel.");
        return book.GetPart(PackUriHelper.ResolvePartUri(link.SourceUri, link.TargetUri));
    }

    private static XmlReader Reader(Stream stream)
    {
        return XmlReader.Create(stream, new XmlReaderSettings {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxCharacters
        });
    }

    private static XElement ReadXml(PackagePart part)
    {
        using (var stream = part.GetStream(FileMode.Open, FileAccess.Read))
        using (var reader = Reader(stream)) return XElement.Load(reader);
    }

    private static string Text(XElement item)
    {
        if (item == null) return "";
        return String.Concat(item.Elements().Select(e => e.Name == X + "t" ? e.Value :
            e.Name == X + "r" ? (string)e.Element(X + "t") : ""));
    }

    private static int Column(string address, int fallback, int row)
    {
        if (address == null) return fallback;
        int n = 0, i = 0;
        while (i < address.Length && address[i] >= 'A' && address[i] <= 'Z')
            n = checked(n * 26 + address[i++] - 'A' + 1);
        if (n == 0 || address.Substring(i) != row.ToString(CultureInfo.InvariantCulture))
            throw new InvalidDataException("Некорректный адрес ячейки Excel.");
        return n - 1;
    }

    internal static ExportTable Read(byte[] data, string selected, Func<string[], string> choose)
    {
        using (var stream = new MemoryStream(data, false))
        using (var book = Package.Open(stream, FileMode.Open, FileAccess.Read))
        {
            var main = Part(book, book.GetRelationshipsByType(Rel + "officeDocument").Single());
            var xml = ReadXml(main);
            var sheets = xml.Element(X + "sheets");
            if (sheets == null) throw new InvalidDataException("Нет листов в формате Excel XLSX.");
            var visible = sheets.Elements(X + "sheet")
                .Where(e => ((string)e.Attribute("state") ?? "visible") == "visible")
                .ToDictionary(e => (string)e.Attribute("name"),
                    e => main.GetRelationship((string)e.Attribute(XName.Get("id", Rel.TrimEnd('/')))));
            string[] names = visible.Where(p => p.Value.RelationshipType == Rel + "worksheet").Select(p => p.Key).ToArray();
            if (names.Length == 0) throw new InvalidDataException("В книге нет видимых таблиц.");
            if (selected == null)
            {
                if (names.Length == 1) selected = names[0];
                else if (choose != null) selected = choose(names);
                else throw new InvalidDataException("Откройте книгу через «Следить за файлом» и выберите лист.");
                if (selected == null) return null;
            }
            if (!names.Contains(selected)) throw new InvalidDataException("Лист «" + selected + "» недоступен.");
            var properties = xml.Element(X + "workbookPr");
            bool date1904 = properties != null && ((bool?)properties.Attribute("date1904") ?? false);
            var table = new ExportTable { Sheet = selected, Date1904 = date1904 };
            var strings = new List<string>();
            var shared = main.GetRelationshipsByType(Rel + "sharedStrings").SingleOrDefault();
            if (shared != null)
            {
                using (var input = Part(book, shared).GetStream(FileMode.Open, FileAccess.Read))
                using (var reader = Reader(input))
                    if (reader.ReadToDescendant("si", X.NamespaceName))
                        do { using (var child = reader.ReadSubtree()) strings.Add(Text(XElement.Load(child))); }
                        while (reader.ReadToNextSibling("si", X.NamespaceName));
            }
            using (var input = Part(book, visible[selected]).GetStream(FileMode.Open, FileAccess.Read))
            using (var reader = Reader(input))
            {
                if (!reader.ReadToDescendant("sheetData", X.NamespaceName) || !reader.ReadToDescendant("row", X.NamespaceName))
                    throw new InvalidDataException("Лист Excel пуст.");
                int number = 0, chars = 0;
                do
                {
                    XElement row;
                    using (var child = reader.ReadSubtree()) row = XElement.Load(child);
                    int next = (int?)row.Attribute("r") ?? number + 1;
                    if (next <= number) throw new InvalidDataException("Неверный порядок строк Excel.");
                    number = next;
                    var line = new ExportLine { Number = number };
                    var values = new List<string>();
                    int previous = -1;
                    foreach (var cell in row.Elements(X + "c"))
                    {
                        int index = Column((string)cell.Attribute("r"), previous + 1, number);
                        if (index <= previous) throw new InvalidDataException("Повтор столбца Excel в строке " + number + ".");
                        previous = index;
                        string type = (string)cell.Attribute("t") ?? "n";
                        string value = (string)cell.Element(X + "v") ?? "";
                        if (cell.Element(X + "f") != null || type == "e" || type == "b")
                        {
                            line.Invalid.Add(index);
                            value = "[формула, ошибка или логическое значение]";
                        }
                        else if (type == "inlineStr") value = Text(cell.Element(X + "is"));
                        else if (type == "s") value = strings[Int32.Parse(value, CultureInfo.InvariantCulture)];
                        else if (type == "n" && value.Length != 0) line.Numeric.Add(index);
                        else if (type != "n" && type != "d" && type != "str")
                            throw new InvalidDataException("Неизвестный тип ячейки в строке " + number + ".");
                        if (value.Length == 0) continue;
                        if (index >= 256 || (chars += value.Length) > MaxCharacters)
                            throw new InvalidDataException("Слишком большой лист. Сохраните только таблицу измерений.");
                        while (values.Count < index) values.Add("");
                        values.Add(value);
                    }
                    line.Cells = values.ToArray();
                    table.Add(line);
                } while (reader.ReadToNextSibling("row", X.NamespaceName));
            }
            return table;
        }
    }

    internal static string Date(string text, bool date1904, bool clock)
    {
        double serial = Double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (Double.IsNaN(serial) || serial < 0 || serial >= (clock ? 1 : 2958466) ||
            (!clock && !date1904 && serial < 61))
            throw new FormatException("Недопустимое значение даты или времени Excel.");
        if (!clock && date1904) serial += 1462;
        if (serial >= 2958466) throw new FormatException("Дата за пределами календаря Excel.");
        var dt = DateTime.FromOADate(serial);
        return dt.ToString(clock ? "HH:mm:ss.fff" : dt.TimeOfDay == TimeSpan.Zero ?
            "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    }
}
