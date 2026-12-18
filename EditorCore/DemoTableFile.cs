using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace Kvant.Editor
{
    // Local XML storage. Rows and their audit are published together.
    public sealed class DemoTableFile
    {
        private readonly string path;
        private byte[] revision;
        private XElement previousAudit;
        private int savedAuditCount;

        private DemoTableFile(string path, byte[] revision, XDocument snapshot)
        {
            this.path = path;
            this.revision = revision;
            previousAudit = new XElement(snapshot.Root.Element("audit"));
            Session = new EditorSession(ReadRows(snapshot));
            var source = snapshot.Root.Element("source");
            // Older files kept the first imported values in the audit trail.
            SourceRows = (source == null
                ? previousAudit.Descendants("row").Select(ReadRow).Concat(Session.View())
                    .Where(row => row.Get("KvantSourceKey") != null).GroupBy(row => row.Id).Select(g => g.First())
                : source.Elements("row").Select(ReadRow)).ToDictionary(row => row.Id);
        }

        public EditorSession Session { get; private set; }

        internal Dictionary<int, Measurement> SourceRows { get; private set; }
        internal bool SourceChanged { get; set; }

        public static DemoTableFile Create(string path, IEnumerable<Measurement> rows)
        {
            path = FullPath(path);
            var session = new EditorSession(rows);
            using (Lock(path))
            {
                if (File.Exists(path) || File.Exists(path + ".bak"))
                    throw new IOException("A demo table or its backup already exists.");
                var snapshot = BuildSnapshot(session.View(), new XElement("audit"));
                return new DemoTableFile(path, Publish(path, snapshot, false), snapshot);
            }
        }

        public static DemoTableFile Open(string path)
        {
            path = FullPath(path);
            byte[] data = File.ReadAllBytes(path);
            return new DemoTableFile(path, data, Parse(data));
        }

        internal IEnumerable<AuditEntry> History()
        {
            foreach (var entry in Session.Audit.Skip(savedAuditCount).Reverse()) yield return entry;
            foreach (var entry in previousAudit.Elements("entry").Reverse())
            {
                var changes = entry.Elements("change").Select(change => new RowChange(
                    change.Element("before") == null ? null : ReadRow(change.Element("before").Element("row")),
                    change.Element("after") == null ? null : ReadRow(change.Element("after").Element("row"))));
                yield return new AuditEntry(((DateTime)entry.Attribute("utc")).ToUniversalTime(),
                    (string)entry.Element("reason"), changes);
            }
        }

        internal DemoTableFile LastSaved()
        {
            return new DemoTableFile(path, revision, Parse(revision));
        }

        private void CheckRevision()
        {
            if (!File.ReadAllBytes(path).SequenceEqual(revision))
                throw new IOException("Файл изменился в другом окне. Сохраните локальные правки в отдельную копию.");
        }

        private XDocument Snapshot()
        {
            var audit = new XElement(previousAudit);
            audit.Add(Session.Audit.Skip(savedAuditCount).Select(WriteAudit));
            var snapshot = BuildSnapshot(Session.View(), audit);
            snapshot.Root.Add(new XElement("source", SourceRows.Values.Select(WriteRow)));
            return snapshot;
        }

        internal void SaveCopy(string destination)
        {
            destination = FullPath(destination);
            using (Lock(destination))
            {
                if (File.Exists(destination) || File.Exists(destination + ".bak"))
                    throw new IOException("Выберите новое имя копии.");
                Publish(destination, Snapshot(), false);
            }
        }

        public void Save()
        {
            using (Lock(path))
            {
                CheckRevision();
                if (Session.Audit.Count == savedAuditCount && !SourceChanged) return;
                var snapshot = Snapshot();
                revision = Publish(path, snapshot, true);
                SourceChanged = false;
                previousAudit = new XElement(snapshot.Root.Element("audit"));
                savedAuditCount = Session.Audit.Count;
            }
        }

        public static DemoTableFile RestorePrevious(string path, string reason)
        {
            if (String.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A restore reason is required.", "reason");
            bool recovered = false;
            var file = OpenOrRecover(path, delegate { recovered = true; return true; });
            return recovered ? file : file.RestoreBackup(reason);
        }

        internal static DemoTableFile OpenOrRecover(string path, Func<string, bool> confirm)
        {
            path = FullPath(path);
            byte[] current = null;
            try
            {
                current = File.ReadAllBytes(path);
                return new DemoTableFile(path, current, Parse(current));
            }
            catch (Exception ex)
            {
                if (!(ex is XmlException || ex is InvalidDataException || ex is FormatException ||
                      ex is ArgumentException || ex is OverflowException || ex is FileNotFoundException) ||
                    !File.Exists(path + ".bak")) throw;
            }
            using (Lock(path))
            {
                byte[] backup = File.ReadAllBytes(path + ".bak");
                var snapshot = Parse(backup);
                var previous = new DemoTableFile(path, backup, snapshot);
                previous.History().Count();
                string damaged = current == null ? null : path + "." + Guid.NewGuid().ToString("N") + ".damaged";
                if (!confirm(damaged)) return null;
                if ((current == null ? File.Exists(path) : !File.ReadAllBytes(path).SequenceEqual(current)) ||
                    !File.ReadAllBytes(path + ".bak").SequenceEqual(backup))
                    throw new IOException("Во время восстановления файлы изменились. Откройте таблицу заново.");
                previous.revision = Publish(path, snapshot, current != null, damaged);
                return previous;
            }
        }

        internal DemoTableFile RestoreBackup(string reason)
        {
            if (String.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("A restore reason is required.", "reason");
            using (Lock(path))
            {
                CheckRevision();
                var current = Parse(revision);
                var backupData = File.ReadAllBytes(path + ".bak");
                var backup = Parse(backupData);
                var previous = new DemoTableFile(path, backupData, backup);
                var before = ReadRows(current).ToDictionary(row => row.Id);
                var after = ReadRows(backup).ToDictionary(row => row.Id);
                var changes = Differences(before, after);
                var audit = new XElement(current.Root.Element("audit"));
                var sourceChanges = Differences(SourceRows, previous.SourceRows);
                if (sourceChanges.Count != 0)
                    audit.Add(WriteAudit(new AuditEntry("Восстановление источника · " + reason.Trim(), sourceChanges)));
                if (changes.Count != 0 || sourceChanges.Count == 0)
                    audit.Add(WriteAudit(new AuditEntry(reason.Trim(), changes)));
                var restored = BuildSnapshot(after.Values.OrderBy(row => row.Id), audit);
                restored.Root.Add(new XElement("source", previous.SourceRows.Values.Select(WriteRow)));
                return new DemoTableFile(path, Publish(path, restored, true), restored);
            }
        }

        private static List<RowChange> Differences(Dictionary<int, Measurement> before, Dictionary<int, Measurement> after)
        {
            var changes = new List<RowChange>();
            foreach (int id in before.Keys.Union(after.Keys).OrderBy(id => id))
            {
                Measurement oldRow, newRow;
                before.TryGetValue(id, out oldRow);
                after.TryGetValue(id, out newRow);
                if (oldRow == null || !oldRow.HasSameValues(newRow))
                    changes.Add(new RowChange(oldRow, newRow));
            }
            return changes;
        }

        private static string FullPath(string path)
        {
            if (!String.Equals(Path.GetExtension(path), ".kvantdemo", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Demo tables require the .kvantdemo extension.", "path");
            return Path.GetFullPath(path);
        }

        private static FileStream Lock(string path)
        {
            return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }

        private static byte[] Publish(string path, XDocument snapshot, bool replace, string preserveAs = null)
        {
            byte[] data;
            using (var buffer = new MemoryStream())
            {
                using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings
                {
                    NewLineHandling = NewLineHandling.Entitize
                }))
                    snapshot.Save(writer);
                data = buffer.ToArray();
            }

            string staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                if (replace) File.Replace(staged, path, preserveAs ?? path + ".bak");
                else File.Move(staged, path);
                return data;
            }
            finally
            {
                if (File.Exists(staged)) File.Delete(staged);
            }
        }

        private static XDocument BuildSnapshot(IEnumerable<Measurement> rows, XElement audit)
        {
            return new XDocument(new XElement("kvant-demo", new XAttribute("version", "1"),
                new XElement("rows", rows.Select(WriteRow)), audit));
        }

        private static XDocument Parse(byte[] data)
        {
            using (var stream = new MemoryStream(data))
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
            {
                var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
                if (document.Root == null || document.Root.Name != "kvant-demo" ||
                    (string)document.Root.Attribute("version") != "1" ||
                    document.Root.Elements("rows").Count() != 1 || document.Root.Elements("audit").Count() != 1)
                    throw new InvalidDataException("Unknown demo table format.");
                return document;
            }
        }

        private static IEnumerable<Measurement> ReadRows(XDocument document)
        {
            return document.Root.Element("rows").Elements("row").Select(ReadRow);
        }

        private static Measurement ReadRow(XElement node)
        {
            return new Measurement((int)node.Attribute("id"), node.Elements("field").Select(field =>
                new KeyValuePair<string, object>((string)field.Attribute("name"), ReadValue(field))));
        }

        private static XElement WriteRow(Measurement row)
        {
            return new XElement("row", new XAttribute("id", row.Id), row.CopyFields().Select(pair =>
            {
                TypeCode type = Convert.GetTypeCode(pair.Value);
                object value = pair.Value;
                if (type == TypeCode.Double) value = BitConverter.DoubleToInt64Bits((double)value);
                if (type == TypeCode.DateTime) value = ((DateTime)value).ToBinary();
                return new XElement("field", new XAttribute("name", pair.Key), new XAttribute("type", type),
                    Convert.ToString(value, CultureInfo.InvariantCulture));
            }));
        }

        private static object ReadValue(XElement field)
        {
            switch ((string)field.Attribute("type"))
            {
                case "Empty": return null;
                case "String": return field.Value;
                case "DateTime": return DateTime.FromBinary((long)field);
                case "Double": return BitConverter.Int64BitsToDouble((long)field);
                case "Int32": return (int)field;
                case "Int16": return checked((short)(int)field);
                case "Byte": return checked((byte)(int)field);
                case "Boolean": return Boolean.Parse(field.Value);
                default: throw new InvalidDataException("Unknown demo field type.");
            }
        }

        private static XElement WriteAudit(AuditEntry entry)
        {
            return new XElement("entry", new XAttribute("utc", entry.UtcTime),
                new XElement("reason", entry.Reason), entry.Changes.Select(change =>
                    new XElement("change", new XAttribute("id", change.Id),
                        change.Before == null ? null : new XElement("before", WriteRow(change.Before)),
                        change.After == null ? null : new XElement("after", WriteRow(change.After)))));
        }
    }
}
