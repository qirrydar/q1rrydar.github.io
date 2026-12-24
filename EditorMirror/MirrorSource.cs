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
    // Keep the 0.14 BDE field list and anonymous row signature independent of optional export columns.
    private static readonly string[] ExportFields = Fields.Concat(new[] {
        "Method", "Procedure", "Calibration", "Replicates"
    }).ToArray();
    private static readonly string[][] Headings =
    {
        new[] { "Дата и время", "Дата", "DT", "Дата измерения", "Дата/время" },
        new[] { "Название", "Наименование", "Name", "Название образца", "Наименование образца" },
        new[] { "Элемент", "Element" },
        new[] { "Содержание в образце", "С в образце", "C в образце", "В образце", "Conc", "Концентрация в образце" },
        new[] { "Размерность образца", "Ед. образца", "Razm" },
        new[] { "СКО", "SKO" },
        new[] { "Содержание в пробе", "С в пробе", "C в пробе", "В пробе", "ProbaConc", "Концентрация в пробе" },
        new[] { "Размерность пробы", "Ед. пробы", "ProbaRazm" },
        new[] { "Метод", "Method" },
        new[] { "Методика", "Procedure", "MethodicName" },
        new[] { "Калибровка", "Calibration", "KalibrName" },
        new[] { "Параллельные определения", "Replicates" }
    };

    internal static string GuessField(string header)
    {
        string clean = String.Join(" ", header.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        for (int i = 0; i < Headings.Length; i++)
            if (Headings[i].Contains(clean, StringComparer.OrdinalIgnoreCase)) return ExportFields[i];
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

    internal static IList<Measurement> Parse(string text, out string[] supplied)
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
            supplied = ExportFields.Where((field, i) => columns[i] >= 0)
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
                    var values = new Dictionary<string, object>(ExportFields.Length + 2);
                    double[] series = null;
                    for (int i = 0; i < ExportFields.Length; i++)
                    {
                        if (i >= Fields.Length && columns[i] < 0) continue;
                        string cell = columns[i] < 0 ? "" : cells[columns[i]];
                        string field = ExportFields[i];
                        if (field == "DT") values.Add(field, ParseDate(cell, time < 0 ? "" : cells[time]));
                        else if (field == "Conc" || field == "SKO" || field == "ProbaConc") values.Add(field, ParseNumber(cell));
                        else if (field == "Replicates")
                        {
                            series = JournalMath.Decode(cell);
                            values.Add(field, JournalMath.Encode(series));
                        }
                        else values.Add(field, cell ?? "");
                    }
                    values.Add("RSKO", ParseNumber(rsko < 0 ? "" : cells[rsko]));
                    if (series != null && series.Length > 0)
                    {
                        // Only fill empty summaries. Never discard an explicit result from the source.
                        double? mean, deviation, relative;
                        JournalMath.Statistics(series, out mean, out deviation, out relative);
                        if (values["Conc"] == null) values["Conc"] = mean;
                        if (values["SKO"] == null) values["SKO"] = deviation;
                        if (values["RSKO"] == null) values["RSKO"] = relative;
                    }
                    else if (id >= 0 && columns.Take(4).All(i => String.IsNullOrWhiteSpace(cells[i])))
                        throw new FormatException("Есть ID, но нет данных измерения. Проверьте выгрузку. Таблица не изменена.");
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

    private static readonly string[] dates = { "d.M.yyyy", "yyyy-MM-dd" };
    private static readonly string[] times = { "H:mm", "H:mm:ss.FFFFFFF" };
    private static readonly string[] formats = dates.Concat(from day in dates from clock in times
        from separator in new[] { " ", "'T'" } select day + separator + clock).ToArray();

    internal static object ParseDate(string date, string time)
    {
        date = date.Trim();
        time = time.Trim();
        if (date.Length == 0 && time.Length == 0) return null;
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

    internal static bool KeepLocal(Measurement old, Measurement current, string field)
    {
        if (!Equals(current.Get(field), old.Get(field))) return true;
        if ((field == "ProbaConc" || field == "ProbaRazm") && current.Get("SampleStored") != null) return true;
        // A recalculated number can equal the previous source by coincidence.
        if (field == "ReplicateNumbers" || field == "Replicates" || field == "Conc" || field == "SKO" || field == "RSKO" ||
            field == "ProbaConc" || field == "ProbaRazm")
            return current.Get("ManualResult") != null || !Equals(current.Get("Replicates"), old.Get("Replicates"));
        return false;
    }

    internal static IEnumerable<string> RowFields(Measurement row, string[] supplied)
    {
        // A replacement series without explicit numbering must not inherit gaps from a previous import.
        if (supplied.Contains("Replicates") && !supplied.Contains("ReplicateNumbers"))
            supplied = supplied.Concat(new[] { "ReplicateNumbers" }).ToArray();
        // A series may supply deviation values even when the file has no deviation columns.
        return row.Get("Replicates") == null ? supplied : supplied.Union(new[] { "SKO", "RSKO" });
    }

    internal static void CheckBlank(Measurement old, Measurement current, Measurement incoming, string[] supplied)
    {
        if (current == null || current.Get("BlankConc") == null) return;
        foreach (var field in new[] { "Element", "Razm" })
            if (supplied.Contains(field) && !Equals(old.Get(field), incoming.Get(field)) &&
                !Equals(current.Get(field), incoming.Get(field)))
                throw new FormatException("Строка № " + current.Id + ". Изменился элемент или размерность. " +
                    "Сначала отключите холостой образец через «Список» и проверьте выгрузку.");
    }

    internal static int Synchronize(DemoTableFile file, IList<Measurement> rows, string[] supplied, ImportMatch match = null)
    {
        if (match == null) match = ImportMatch.Create(file,rows);
        var keys = new HashSet<string>(file.SourceRows.Values.Select(row => (string)row.Get(SourceKey)));
        int nextId = Math.Max(0, file.SourceRows.Keys.Concat(file.Session.Rows.Select(row => row.Id)).DefaultIfEmpty().Max());
        var updates = new List<Measurement>();
        var changes = new List<RowChange>();
        var sourceOnly = new List<RowChange>();
        foreach (var incoming in rows)
        {
            var old = match.Previous(incoming);
            if (old == null)
            {
                var added = incoming.WithId(checked(++nextId));
                string key = (string)incoming.Get(SourceKey);
                if (!keys.Add(key))
                {
                    if (!key.StartsWith("row:", StringComparison.Ordinal))
                        throw new FormatException("Повторяется ID измерения.");
                    // A genuinely new row can now contain the original values of an edited one.
                    string fresh = "row:" + Guid.NewGuid().ToString("N");
                    keys.Add(fresh);
                    added = added.WithValue(SourceKey, fresh);
                }
                updates.Add(added);
                changes.Add(new RowChange(null, added));
                continue;
            }
            var current = file.Session.GetRow(old.Id);
            CheckBlank(old, current, incoming, supplied);
            var merged = current;
            var latest = old;
            foreach (string field in RowFields(incoming, supplied))
            {
                object value = incoming.Get(field);
                latest = latest.WithValue(field, value);
                if (current != null && !KeepLocal(old, current, field))
                    merged = merged.WithValue(field, value);
            }
            if (latest != old)
            {
                if (current != null && current.Get("SampleStored") != null)
                {
                    if (Equals(current.Get("StoredConc"), old.Get("ProbaConc")))
                        merged = merged.WithValue("StoredConc", latest.Get("ProbaConc"));
                    if (Equals(current.Get("StoredUnit"), old.Get("ProbaRazm")))
                        merged = merged.WithValue("StoredUnit", latest.Get("ProbaRazm"));
                    if (!Equals(current.Get("Conc"), merged.Get("Conc")) || !Equals(current.Get("Razm"), merged.Get("Razm")))
                        merged = JournalMath.Prepare(merged);
                }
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
