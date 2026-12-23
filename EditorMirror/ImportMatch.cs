using System;
using System.Collections.Generic;
using System.Linq;
using Kvant.Editor;

// Match against the last source snapshot. A row: key is a durable local link,
// even when the values used to construct it on first import have since changed.
internal sealed class ImportMatch
{
    internal delegate Measurement Choose(Measurement incoming, Measurement[] candidates);
    private readonly Dictionary<Measurement,Measurement> matched = new Dictionary<Measurement,Measurement>();
    private readonly HashSet<int> used = new HashSet<int>();

    internal Measurement Previous(Measurement row)
    {
        Measurement old;
        return matched.TryGetValue(row,out old) ? old : null;
    }

    private void Pair(Measurement row, Measurement old)
    {
        if (!used.Add(old.Id)) throw new FormatException("Повторная привязка к одной исходной строке.");
        matched.Add(row,old);
    }

    private static string Key(Measurement r) { return (string)r.Get(MirrorSource.SourceKey); }
    private static string Text(string value) { return (value ?? "").Trim().ToUpperInvariant(); }

    private static object Identity(Measurement r)
    {
        return new { r.Timestamp, Name = Text(r.Name), Element = Text(r.Element) };
    }

    private static object Results(Measurement r)
    {
        return new { Conc = r.Get("Conc"), Unit = r.Get("Razm"), S = r.Get("SKO"), R = r.Get("RSKO"),
            Sample = r.Get("ProbaConc"), SampleUnit = r.Get("ProbaRazm") };
    }

    // Reserve unchanged records before looking at corrections, independently of export order.
    private void MatchBy(Measurement[] incoming, Measurement[] saved, Func<Measurement,object> field, bool unique)
    {
        var existing = saved.Where(r => !used.Contains(r.Id)).ToLookup(field);
        foreach (var group in incoming.Where(r => !matched.ContainsKey(r)).GroupBy(field))
        {
            if (group.Key == null) continue;
            var options = existing[group.Key];
            if (unique && (group.Count() != 1 || options.Count() != 1)) continue;
            using (var items = options.GetEnumerator())
                foreach (var row in group)
                {
                    if (!items.MoveNext()) break;
                    Pair(row,items.Current);
                }
        }
    }

    private void Ask(Measurement row, Measurement[] candidates, Choose choose)
    {
        if (choose == null)
            throw new FormatException("Для «" + row.Name + "» требуется сверка. Откройте выгрузку вручную через «Загрузить файл».");
        var selected = choose(row,candidates);
        if (selected == null) return; // User explicitly chose a separate measurement.
        if (!candidates.Contains(selected)) throw new FormatException("Недопустимый выбор измерения.");
        Pair(row,selected);
    }

    internal static ImportMatch Create(DemoTableFile file, IList<Measurement> rows, Choose choose = null, bool full = false)
    {
        var result = new ImportMatch();
        var original = file.SourceRows.Values.ToDictionary(Key);
        if (original.Count == 0) return result;
        foreach (var row in rows.Where(r => Key(r).StartsWith("id:",StringComparison.Ordinal)))
        {
            Measurement old;
            if (original.TryGetValue(Key(row),out old)) result.Pair(row,old);
        }

        var saved = original.Values.Where(r => Key(r).StartsWith("row:",StringComparison.Ordinal)).OrderBy(r => r.Id).ToArray();
        if (saved.Length == 0) return result;
        var index = saved.ToLookup(Identity);
        var unmatched = new List<Measurement>();
        foreach (var group in rows.Where(r => Key(r).StartsWith("row:",StringComparison.Ordinal)).GroupBy(Identity))
        {
            var past = index[group.Key].ToArray();
            if (past.Length == 0) { unmatched.AddRange(group); continue; }
            var batch = group.ToArray();
            if (past.Length > 1 || batch.Length > 1)
            {
                result.MatchBy(batch,past,r => new { Value = Results(r), Series = r.Get("Replicates"),
                    Method = r.Get("Method"), Procedure = r.Get("Procedure"), Calibration = r.Get("Calibration") },false);
                result.MatchBy(batch,past,r => r.Get("Replicates"),true);
                result.MatchBy(batch,past,Results,true);
                result.MatchBy(batch,past,r => r.Get("Conc"),true);
            }
            var pending = batch.Where(r => !result.matched.ContainsKey(r)).ToArray();
            var options = past.Where(r => !result.used.Contains(r.Id)).ToArray();
            if (pending.Length == 0) continue;
            if (options.Length == 0) { unmatched.AddRange(pending); continue; }
            var first = pending[0];
            bool complete = first.Timestamp.HasValue && !String.IsNullOrWhiteSpace(first.Name) && !String.IsNullOrWhiteSpace(first.Element);
            if (pending.Length == 1 && options.Length == 1 && (complete || Results(first).Equals(Results(options[0]))))
                result.Pair(first,options[0]);
            else
                foreach (var row in pending)
                {
                    var available = options.Where(r => !result.used.Contains(r.Id)).ToArray();
                    if (available.Length == 0) break;
                    result.Ask(row,available,choose);
                }
        }

        // A changed identity needs confirmation. Never infer it from a row number.
        if (unmatched.Count == 0) return result;
        var remaining = saved.Where(r => !result.used.Contains(r.Id)).ToArray();
        var byTime = remaining.Where(r => r.Timestamp.HasValue).ToLookup(r => r.Timestamp);
        var byName = remaining.ToLookup(r => new { Name = Text(r.Name), Element = Text(r.Element) });
        foreach (var row in unmatched)
        {
            var candidates = byTime[row.Timestamp].Where(r =>
                Text(r.Name) == Text(row.Name) || Text(r.Element) == Text(row.Element));
            var sameSample = byName[new { Name = Text(row.Name), Element = Text(row.Element) }];
            if (full) candidates = candidates.Union(sameSample);
            else if (choose != null && row.Timestamp.HasValue)
                candidates = candidates.Union(sameSample.Where(r => r.Timestamp.HasValue &&
                    r.Timestamp.Value.Date == row.Timestamp.Value.Date && Results(r).Equals(Results(row))));
            var available = candidates.Where(r => !result.used.Contains(r.Id)).ToArray();
            if (available.Length > 0) result.Ask(row,available,choose);
        }
        return result;
    }
}
