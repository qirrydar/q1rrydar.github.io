using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Kvant.Editor
{
    public sealed class RowChange
    {
        internal RowChange(Measurement before, Measurement after)
        {
            Before = before;
            After = after;
        }

        // A missing Before means add. A missing After means delete.
        public Measurement Before { get; private set; }
        public Measurement After { get; private set; }
        public int Id { get { return (Before ?? After).Id; } }
    }

    public sealed class AuditEntry
    {
        internal AuditEntry(string reason, IEnumerable<RowChange> changes)
        {
            UtcTime = DateTime.UtcNow;
            Reason = reason;
            Changes = new ReadOnlyCollection<RowChange>(changes.ToList());
        }

        internal AuditEntry(DateTime utc, string reason, IEnumerable<RowChange> changes)
            : this(reason, changes)
        {
            UtcTime = utc;
        }

        public DateTime UtcTime { get; private set; }
        public string Reason { get; private set; }
        public ReadOnlyCollection<RowChange> Changes { get; private set; }
    }

    public sealed class EditorSession
    {
        private readonly Dictionary<int, Measurement> original;
        private readonly Dictionary<int, Measurement> current;
        private readonly Stack<AuditEntry> undo = new Stack<AuditEntry>();
        private readonly List<AuditEntry> audit = new List<AuditEntry>();

        public EditorSession(IEnumerable<Measurement> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            original = source.ToDictionary(row => row.Id);
            current = new Dictionary<int, Measurement>(original);
        }

        public ReadOnlyCollection<AuditEntry> Audit { get { return audit.AsReadOnly(); } }
        internal IEnumerable<Measurement> Rows { get { return current.Values; } }
        public bool CanUndo { get { return undo.Count != 0; } }
        public int ChangedCount { get { return PendingChanges().Count; } }

        public IList<RowChange> PendingChanges()
        {
            var changes = new List<RowChange>();
            foreach (int id in original.Keys.Union(current.Keys).OrderBy(id => id))
            {
                Measurement before, after;
                original.TryGetValue(id, out before);
                current.TryGetValue(id, out after);
                if (before == null || !before.HasSameValues(after))
                    changes.Add(new RowChange(before, after));
            }
            return changes.AsReadOnly();
        }

        // Date bounds are inclusive calendar days. Null timestamps appear last.
        public IList<Measurement> View(string search = null, string element = null,
            DateTime? from = null, DateTime? through = null)
        {
            return Filter(current.Values, search, element, from, through, false).ToList().AsReadOnly();
        }

        internal static IEnumerable<Measurement> Filter(IEnumerable<Measurement> rows, string search, string element,
            DateTime? from, DateTime? through, bool oldestFirst)
        {
            if (from.HasValue && through.HasValue && from.Value.Date > through.Value.Date)
                throw new ArgumentException("Start date is after end date.");

            var filtered = rows.Where(row =>
                (String.IsNullOrEmpty(search) ||
                    Contains(row.Name, search) || Contains(row.Element, search)) &&
                (String.IsNullOrEmpty(element) ||
                    String.Equals(row.Element, element, StringComparison.OrdinalIgnoreCase)) &&
                (!from.HasValue || (row.Timestamp.HasValue && row.Timestamp.Value.Date >= from.Value.Date)) &&
                (!through.HasValue || (row.Timestamp.HasValue && row.Timestamp.Value.Date <= through.Value.Date)));
            return oldestFirst
                ? filtered.OrderBy(row => row.Timestamp == null).ThenBy(row => row.Timestamp).ThenBy(row => row.Id)
                : filtered.OrderByDescending(row => row.Timestamp).ThenBy(row => row.Id);
        }

        public void Add(Measurement row, string reason)
        {
            if (row == null) throw new ArgumentNullException("row");
            if (original.ContainsKey(row.Id) || current.ContainsKey(row.Id))
                throw new ArgumentException("ID is already in use.", "row");
            Apply(new[] { new RowChange(null, row) }, reason, true);
        }

        internal void RevertRows(IEnumerable<Measurement> source, string reason)
        {
            var changes = new List<RowChange>();
            foreach (var row in source)
            {
                Measurement local;
                current.TryGetValue(row.Id, out local);
                if (!row.HasSameValues(local)) changes.Add(new RowChange(local, row));
            }
            Apply(changes, reason, true);
        }

        internal void Synchronize(IEnumerable<RowChange> changes, IList<RowChange> sourceOnly)
        {
            Apply(changes, "Синхронизация с выгрузкой КВАНТ", false);
            if (sourceOnly.Count > 0)
                audit.Add(new AuditEntry("Обновление источника при локальных правках", sourceOnly));
            // Undo snapshots from before the refresh could overwrite newer source data.
            undo.Clear();
        }

        public void Edit(IEnumerable<int> ids, string field, object value, string reason)
        {
            Transform(ids, row => row.WithValue(field, value), reason);
        }

        internal Measurement GetRow(int id)
        {
            Measurement row;
            return current.TryGetValue(id, out row) ? row : null;
        }

        // All fields derived from one action share an audit entry and one undo.
        internal void Transform(IEnumerable<int> ids, Func<Measurement, Measurement> update, string reason)
        {
            if (ids == null) throw new ArgumentNullException("ids");
            var changes = ids.Distinct().Select(id =>
            {
                var before = current[id];
                var after = update(before);
                if (after == null || after.Id != id) throw new InvalidOperationException("Некорректный номер строки.");
                return new RowChange(before, after);
            }).Where(change => !change.Before.HasSameValues(change.After)).ToList();
            Apply(changes, reason, true);
        }

        public void Delete(IEnumerable<int> ids, string reason)
        {
            if (ids == null) throw new ArgumentNullException("ids");
            var changes = ids.Distinct().Select(id => new RowChange(current[id], null)).ToList();
            Apply(changes, reason, true);
        }

        public void Undo(string reason)
        {
            if (!CanUndo) return;
            Apply(Reverse(undo.Peek().Changes), reason, false);
            undo.Pop();
        }

        public void RestoreOriginal(string reason)
        {
            Apply(Reverse(PendingChanges()), reason, true);
        }

        private static bool Contains(string value, string search)
        {
            return value != null && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static IEnumerable<RowChange> Reverse(IEnumerable<RowChange> changes)
        {
            return changes.Select(change => new RowChange(change.After, change.Before));
        }

        private void Apply(IEnumerable<RowChange> changes, string reason, bool remember)
        {
            if (String.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("A reason is required.", "reason");
            var entry = new AuditEntry(reason.Trim(), changes);
            if (entry.Changes.Count == 0) return;

            foreach (var change in entry.Changes)
            {
                if (change.After == null) current.Remove(change.Id);
                else current[change.Id] = change.After;
            }
            audit.Add(entry);
            if (remember) undo.Push(entry);
        }
    }
}
