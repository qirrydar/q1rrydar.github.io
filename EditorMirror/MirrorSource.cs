using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Kvant.Editor;

internal static class MirrorSource
{
    internal const string SourceKey = "KvantSourceKey";
    internal static readonly string[] Fields =
        { "DT", "Name", "Element", "Conc", "Razm", "SKO", "ProbaConc", "ProbaRazm" };
    private static readonly string[][] Headings =
    {
        new[] { "Дата и время", "Дата", "DT", "Дата измерения", "Дата/время" },
        new[] { "Название", "Наименование", "Name", "Название образца", "Наименование образца" },
        new[] { "Элемент", "Element" },
        new[] { "Содержание в образце", "С в образце", "C в образце", "В образце", "Conc", "Концентрация в образце" },
        new[] { "Размерность образца", "Ед. образца", "Razm" },
        new[] { "СКО", "SKO" },
        new[] { "Содержание в пробе", "С в пробе", "C в пробе", "В пробе", "ProbaConc", "Концентрация в пробе" },
        new[] { "Размерность пробы", "Ед. пробы", "ProbaRazm" }
    };

    internal static string GuessField(string header)
    {
        string clean = String.Join(" ", header.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        for (int i = 0; i < Headings.Length; i++)
            if (Headings[i].Contains(clean, StringComparer.OrdinalIgnoreCase)) return Fields[i];
        switch (clean.ToUpperInvariant())
        {
            case "ID": case "ID ИСТОЧНИКА": return "ID";
            case "ВРЕМЯ": case "TIME": case "ВРЕМЯ ИЗМЕРЕНИЯ": return "Time";
            case "СКО АБС.": case "АБС. СКО": return "SKO";
            case "ОТН. СКО": case "ОСКО, %": case "ОСКО %": case "ОСКО": case "ОСКО,%": case "RSKO": return "RSKO";
            default: return "";
        }
    }

    private static int Column(string[] headers, params string[] aliases)
    {
        var matches = Enumerable.Range(0, headers.Length)
            .Where(i => aliases.Contains(headers[i].Trim(), StringComparer.OrdinalIgnoreCase)).ToArray();
        if (matches.Length > 1) throw new FormatException("Повторяется столбец «" + aliases[0] + "».");
        return matches.Length == 0 ? -1 : matches[0];
    }

    internal static IList<Measurement> Parse(string text)
    {
        string[] ignored;
        return Parse(text, out ignored);
    }

    private static IList<Measurement> Parse(string text, out string[] supplied)
    {
        var table = ExportTable.FromText(text);
        return new ExportMap(table, table.GuessHeader()).Parse(table, out supplied);
    }

    internal static IList<Measurement> ParseData(string[] headers, IEnumerable<ExportLine> data, out string[] supplied)
    {
        using (var hash = SHA256.Create())
        {
            int[] columns = Headings.Select(aliases => Column(headers, aliases)).ToArray();
            if (columns.Take(4).Any(index => index < 0))
                throw new FormatException("Нужны заголовки: дата, название, элемент и содержание в образце.");
            int id = Column(headers, "ID");
            int time = Column(headers, "Время", "Time");
            int rsko = Column(headers, "ОСКО, %", "ОСКО %", "ОСКО", "RSKO");
            supplied = Fields.Where((field, i) => columns[i] >= 0)
                .Concat(rsko >= 0 ? new[] { "RSKO" } : new string[0]).ToArray();
            var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            var ids = new HashSet<int>();
            var result = new List<Measurement>();
            foreach (var row in data)
            {
                long line = row.Number;
                try
                {
                    string[] cells = row.Cells;
                    if (id >= 0 && columns.Take(4).All(i => String.IsNullOrWhiteSpace(cells[i])))
                        throw new FormatException("Есть ID, но нет данных измерения. Проверьте выгрузку. Таблица не изменена.");
                    var values = new Dictionary<string, object>();
                    for (int i = 0; i < Fields.Length; i++)
                    {
                        string cell = columns[i] < 0 ? "" : cells[columns[i]];
                        if (i == 0) values.Add(Fields[i], ParseDate(cell, time < 0 ? "" : cells[time]));
                        else if (i == 3 || i == 5 || i == 6) values.Add(Fields[i], ParseNumber(cell));
                        else values.Add(Fields[i], cell ?? "");
                    }
                    values.Add("RSKO", ParseNumber(rsko < 0 ? "" : cells[rsko]));
                    string key;
                    if (id >= 0)
                    {
                        int number;
                        if (!Int32.TryParse(cells[id], NumberStyles.Integer, CultureInfo.InvariantCulture, out number) || number <= 0)
                            throw new FormatException("ID должен быть положительным целым числом.");
                        if (!ids.Add(number)) throw new FormatException("Повторяется ID " + number + ".");
                        key = "id:" + number.ToString(CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        var signature = new StringBuilder();
                        foreach (string field in Fields.Concat(new[] { "RSKO" }))
                        {
                            object value = values[field];
                            string part = value is DateTime ? ((DateTime)value).Ticks.ToString(CultureInfo.InvariantCulture) :
                                value is double ? ((double)value).ToString("R", CultureInfo.InvariantCulture) :
                                Convert.ToString(value, CultureInfo.InvariantCulture);
                            signature.Append(part.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
                        }
                        string digest = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(signature.ToString())));
                        int seen;
                        occurrences.TryGetValue(digest, out seen);
                        occurrences[digest] = ++seen;
                        key = "row:" + digest + ":" + seen.ToString(CultureInfo.InvariantCulture);
                    }
                    values.Add(SourceKey, key);
                    result.Add(new Measurement(0, values));
                }
                catch (FormatException error)
                {
                    throw new FormatException("Строка " + line + ": " + error.Message);
                }
            }
            return result;
        }
    }

    private static object ParseDate(string date, string time)
    {
        date = date.Trim();
        time = time.Trim();
        if (date.Length == 0 && time.Length == 0) return null;
        string[] dates = { "d.M.yyyy", "yyyy-MM-dd" };
        string[] times = { "H:mm", "H:mm:ss.FFFFFFF" };
        var formats = dates.Concat(from day in dates from clock in times
            from separator in new[] { " ", "'T'" } select day + separator + clock).ToArray();
        DateTime value;
        if (time.Length != 0 && DateTime.TryParseExact(date, dates, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
            date += " " + time;
        else if (time.Length != 0)
        {
            DateTime stamp, clock;
            if (!DateTime.TryParseExact(date, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out stamp) ||
                !DateTime.TryParseExact(time, times, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault, out clock) ||
                stamp.TimeOfDay != clock.TimeOfDay)
                throw new FormatException("Дата и отдельный столбец времени расходятся.");
        }
        if (!DateTime.TryParseExact(date, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
            throw new FormatException("Не распознана дата «" + date + "».");
        return value;
    }

    internal static object ParseNumber(string text)
    {
        if (String.IsNullOrWhiteSpace(text)) return null;
        double number;
        if (!Double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out number) ||
            Double.IsInfinity(number) || Double.IsNaN(number))
            throw new FormatException("Не распознано число «" + text + "».");
            if (number == 0 && text.TakeWhile(c => c != 'e' && c != 'E').Any(c => c >= '1' && c <= '9'))
                throw new FormatException("Число «" + text + "» слишком мало для хранения без потери значения.");
        return number;
    }

    internal static int Import(DemoTableFile file, string text)
    {
        string[] supplied;
        var rows = Parse(text, out supplied);
        return Synchronize(file, rows, supplied);
    }

    internal static int Synchronize(DemoTableFile file, IList<Measurement> rows, string[] supplied)
    {
        var sources = file.SourceRows.Values.ToDictionary(row => (string)row.Get(SourceKey));
        var local = file.Session.View().ToDictionary(row => row.Id);
        int nextId = Math.Max(0, file.SourceRows.Keys.Concat(local.Keys).DefaultIfEmpty().Max());
        var updates = new List<Measurement>();
        var changes = new List<RowChange>();
        var sourceOnly = new List<RowChange>();
        foreach (var incoming in rows)
        {
            Measurement old;
            if (!sources.TryGetValue((string)incoming.Get(SourceKey), out old))
            {
                var added = new Measurement(checked(++nextId), incoming.CopyFields());
                updates.Add(added);
                changes.Add(new RowChange(null, added));
                continue;
            }
            Measurement current;
            local.TryGetValue(old.Id, out current);
            var merged = current;
            var latest = old;
            foreach (string field in supplied)
            {
                object value = incoming.Get(field);
                latest = latest.WithValue(field, value);
                if (current != null && Equals(current.Get(field), old.Get(field)))
                    merged = merged.WithValue(field, value);
            }
            if (latest != old)
            {
                updates.Add(latest);
                if (!old.HasSameValues(current)) sourceOnly.Add(new RowChange(old, latest));
            }
            if (current != merged) changes.Add(new RowChange(current, merged));
        }
        if (updates.Count == 0) return 0;
        file.Session.Synchronize(changes, sourceOnly);
        foreach (var row in updates) file.SourceRows[row.Id] = row;
        file.SourceChanged = true;
        return updates.Count;
    }
}
