using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace Kvant.Editor
{
    // Local XML storage. Rows and their audit are published together.
    public sealed class DemoTableFile
    {
        private readonly string path;
        // Keep a lossless, compact rollback copy in RAM. The file on disk stays ordinary XML.
        private sealed class Revision
        {
            private readonly byte[] packed;
            internal readonly long Length;

            internal Revision(Stream input)
            {
                Length = input.Length;
                using (var buffer = new MemoryStream())
                {
                    using (var compressor = new DeflateStream(buffer, CompressionMode.Compress, true))
                        input.CopyTo(compressor, 16384);
                    packed = buffer.ToArray();
                }
            }

            internal static Revision Load(string file)
            {
                using (var input = File.OpenRead(file)) return new Revision(input);
            }

            internal Stream Open()
            {
                return new DeflateStream(new MemoryStream(packed, false), CompressionMode.Decompress);
            }

            internal bool Matches(string file)
            {
                using (var stream = File.OpenRead(file))
                using (var saved = Open())
                {
                    if (stream.Length != Length) return false;
                    var expected = new byte[16384];
                    var actual = new byte[expected.Length];
                    long total = 0;
                    int count;
                    while ((count = saved.Read(expected, 0, expected.Length)) != 0)
                    {
                        int offset = 0;
                        while (offset < count)
                        {
                            int read = stream.Read(actual, offset, count - offset);
                            if (read == 0) return false;
                            offset += read;
                        }
                        for (int i = 0; i < count; i++)
                            if (expected[i] != actual[i]) return false;
                        total += count;
                    }
                    return total == Length;
                }
            }
        }

        private Revision revision;
        private int savedAuditCount;

        private static XmlReader Reader(Revision data)
        {
            return XmlReader.Create(data.Open(), new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true
            });
        }

        // The exact file bytes are already needed for conflicts and rollback.
        // Never keep a second tree of all historical rows in the open document.
        private DemoTableFile(string path, Revision revision)
        {
            this.path = path;
            this.revision = revision;
            bool audit = false;
            using (var reader = Reader(revision))
            {
                if (reader.MoveToContent() != XmlNodeType.Element || reader.Name != "kvant-demo" ||
                    reader.NamespaceURI != "" || reader.GetAttribute("version") != "1")
                    throw new InvalidDataException("Unknown demo table format.");
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element || reader.Depth != 1 || reader.NamespaceURI != "") continue;
                    using (var section = reader.ReadSubtree())
                    {
                        if (reader.Name == "rows" && Session == null)
                            Session = new EditorSession(ReadRows(section));
                        else if (reader.Name == "source" && SourceRows == null)
                            SourceRows = ReadRows(section).ToDictionary(row => row.Id);
                        else if (reader.Name == "audit" && !audit) audit = true;
                        else if (reader.Name == "audit" || reader.Name == "rows" || reader.Name == "source")
                            throw new InvalidDataException("Duplicate table section.");
                    }
                }
            }
            if (Session == null || !audit) throw new InvalidDataException("Incomplete demo table.");
            if (SourceRows == null)
            {
                // Older files kept the first imported values in the audit trail.
                SourceRows = ReadAudit().Descendants("row").Select(ReadRow).Concat(Session.View())
                    .Where(row => row.Get("KvantSourceKey") != null).GroupBy(row => row.Id)
                    .ToDictionary(g => g.Key, g => g.First());
            }
            foreach (var row in Session.Rows)
            {
                Measurement original;
                if (SourceRows.TryGetValue(row.Id, out original) && original.HasIdenticalFields(row))
                    SourceRows[row.Id] = row;
            }
        }

        private static bool SeekAudit(XmlReader reader)
        {
            while (reader.Read())
                if (reader.Depth == 1 && reader.NodeType == XmlNodeType.Element &&
                    reader.Name == "audit" && reader.NamespaceURI == "") return true;
            return false;
        }

        private XElement ReadAudit()
        {
            using (var reader = Reader(revision))
            {
                if (!SeekAudit(reader)) throw new InvalidDataException("Missing audit.");
                return (XElement)XNode.ReadFrom(reader);
            }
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
                return new DemoTableFile(path, Publish(path, false, writer =>
                    WriteSnapshot(writer, session.View(), null, null, Enumerable.Empty<AuditEntry>())));
            }
        }

        public static DemoTableFile Open(string path)
        {
            path = FullPath(path);
            var data = Revision.Load(path);
            return new DemoTableFile(path, data);
        }

        internal IEnumerable<AuditEntry> History()
        {
            foreach (var entry in Session.Audit.Skip(savedAuditCount).Reverse()) yield return entry;
            foreach (var entry in ReadAudit().Elements("entry").Reverse())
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
            return new DemoTableFile(path, revision);
        }

        private void CheckRevision()
        {
            if (!revision.Matches(path))
                throw new IOException("Файл изменился в другом окне. Сохраните локальные правки в отдельную копию.");
        }

        private void Snapshot(XmlWriter writer)
        {
            WriteSnapshot(writer, Session.View(), SourceRows.Values, revision, Session.Audit.Skip(savedAuditCount));
        }

        internal void SaveCopy(string destination)
        {
            destination = FullPath(destination);
            using (Lock(destination))
            {
                if (File.Exists(destination) || File.Exists(destination + ".bak"))
                    throw new IOException("Выберите новое имя копии.");
                Publish(destination, false, Snapshot, false);
            }
        }

        public void Save()
        {
            using (Lock(path))
            {
                CheckRevision();
                if (Session.Audit.Count == savedAuditCount && !SourceChanged) return;
                revision = Publish(path, true, Snapshot);
                SourceChanged = false;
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
            Revision current = null;
            try
            {
                current = Revision.Load(path);
                return new DemoTableFile(path, current);
            }
            catch (Exception ex)
            {
                if (!(ex is XmlException || ex is InvalidDataException || ex is FormatException ||
                      ex is ArgumentException || ex is OverflowException || ex is FileNotFoundException) ||
                    !File.Exists(path + ".bak")) throw;
            }
            using (Lock(path))
            {
                var backup = Revision.Load(path + ".bak");
                var previous = new DemoTableFile(path, backup);
                previous.History().Count();
                string damaged = current == null ? null : path + "." + Guid.NewGuid().ToString("N") + ".damaged";
                if (!confirm(damaged)) return null;
                if ((current == null ? File.Exists(path) : !current.Matches(path)) ||
                    !backup.Matches(path + ".bak"))
                    throw new IOException("Во время восстановления файлы изменились. Откройте таблицу заново.");
                using (var saved = backup.Open())
                    Stage(path, current != null, stream => saved.CopyTo(stream, 16384), false, damaged);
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
                var current = LastSaved();
                var previous = new DemoTableFile(path, Revision.Load(path + ".bak"));
                var before = current.Session.Rows.ToDictionary(row => row.Id);
                var after = previous.Session.Rows.ToDictionary(row => row.Id);
                var changes = Differences(before, after);
                var audit = new List<AuditEntry>();
                var sourceChanges = Differences(SourceRows, previous.SourceRows);
                if (sourceChanges.Count != 0)
                    audit.Add(new AuditEntry("Восстановление источника · " + reason.Trim(), sourceChanges));
                if (changes.Count != 0 || sourceChanges.Count == 0)
                    audit.Add(new AuditEntry(reason.Trim(), changes));
                var restored = Publish(path, true, writer => WriteSnapshot(writer,
                    after.Values.OrderBy(row => row.Id), previous.SourceRows.Values, revision, audit));
                return new DemoTableFile(path, restored);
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

        private static Revision Publish(string path, bool replace, Action<XmlWriter> write, bool keep = true)
        {
            return Stage(path, replace, stream => {
                using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize }))
                    write(writer);
            }, keep, null);
        }

        private static Revision Stage(string path, bool replace, Action<Stream> write, bool keep, string preserveAs)
        {
            string staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Revision data = null;
                using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    write(stream);
                    stream.Flush(true);
                    if (keep)
                    {
                        stream.Position = 0;
                        data = new Revision(stream);
                    }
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

        private static void WriteSnapshot(XmlWriter writer, IEnumerable<Measurement> rows,
            IEnumerable<Measurement> source, Revision saved, IEnumerable<AuditEntry> additions)
        {
            writer.WriteStartElement("kvant-demo");
            writer.WriteAttributeString("version", "1");
            writer.WriteStartElement("rows");
            foreach (var row in rows) WriteRow(writer, row);
            writer.WriteEndElement();
            writer.WriteStartElement("audit");
            if (saved != null)
            {
                using (var reader = Reader(saved))
                {
                    if (!SeekAudit(reader)) throw new InvalidDataException("Missing audit.");
                    if (!reader.IsEmptyElement)
                    {
                        reader.Read();
                        while (!reader.EOF && !(reader.NodeType == XmlNodeType.EndElement && reader.Depth == 1))
                            writer.WriteNode(reader, false);
                    }
                }
            }
            foreach (var entry in additions) WriteAudit(writer, entry);
            writer.WriteEndElement();
            if (source != null)
            {
                writer.WriteStartElement("source");
                foreach (var row in source) WriteRow(writer, row);
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
        }

        private static IEnumerable<Measurement> ReadRows(XmlReader section)
        {
            while (section.Read())
            {
                if (section.Depth != 1 || section.NodeType != XmlNodeType.Element ||
                    section.Name != "row" || section.NamespaceURI != "") continue;
                int id = XmlConvert.ToInt32(section.GetAttribute("id"));
                using (var row = section.ReadSubtree())
                    yield return new Measurement(id, ReadFields(row));
            }
        }

        private static IEnumerable<KeyValuePair<string, object>> ReadFields(XmlReader row)
        {
            row.Read();
            row.Read();
            while (!row.EOF)
            {
                if (row.Depth == 1 && row.NodeType == XmlNodeType.Element && row.Name == "field" && row.NamespaceURI == "")
                {
                    var name = row.GetAttribute("name");
                    var type = row.GetAttribute("type");
                    var value = row.ReadElementContentAsString();
                    yield return new KeyValuePair<string, object>(name == null ? null : row.NameTable.Add(name), ReadValue(type, value));
                }
                else row.Read();
            }
        }

        private static Measurement ReadRow(XElement node)
        {
            return new Measurement((int)node.Attribute("id"), node.Elements("field").Select(field =>
                new KeyValuePair<string, object>((string)field.Attribute("name"), ReadValue((string)field.Attribute("type"), field.Value))));
        }

        private static void WriteRow(XmlWriter writer, Measurement row)
        {
            writer.WriteStartElement("row");
            writer.WriteAttributeString("id", XmlConvert.ToString(row.Id));
            foreach (var pair in row.FieldValues)
            {
                TypeCode type = Convert.GetTypeCode(pair.Value);
                object value = pair.Value;
                if (type == TypeCode.Double) value = BitConverter.DoubleToInt64Bits((double)value);
                if (type == TypeCode.DateTime) value = ((DateTime)value).ToBinary();
                writer.WriteStartElement("field");
                writer.WriteAttributeString("name", pair.Key);
                writer.WriteAttributeString("type", type.ToString());
                writer.WriteString(Convert.ToString(value, CultureInfo.InvariantCulture));
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
        }

        private static object ReadValue(string type, string value)
        {
            switch (type)
            {
                case "Empty": return null;
                case "String": return value;
                case "DateTime": return DateTime.FromBinary(XmlConvert.ToInt64(value));
                case "Double": return BitConverter.Int64BitsToDouble(XmlConvert.ToInt64(value));
                case "Int32": return XmlConvert.ToInt32(value);
                case "Int16": return XmlConvert.ToInt16(value);
                case "Byte": return XmlConvert.ToByte(value);
                case "Boolean": return Boolean.Parse(value);
                default: throw new InvalidDataException("Unknown demo field type.");
            }
        }

        private static void WriteAudit(XmlWriter writer, AuditEntry entry)
        {
            writer.WriteStartElement("entry");
            writer.WriteAttributeString("utc", XmlConvert.ToString(entry.UtcTime, XmlDateTimeSerializationMode.RoundtripKind));
            writer.WriteElementString("reason", entry.Reason);
            foreach (var change in entry.Changes)
            {
                writer.WriteStartElement("change");
                writer.WriteAttributeString("id", XmlConvert.ToString(change.Id));
                if (change.Before != null)
                {
                    writer.WriteStartElement("before");
                    WriteRow(writer, change.Before);
                    writer.WriteEndElement();
                }
                if (change.After != null)
                {
                    writer.WriteStartElement("after");
                    WriteRow(writer, change.After);
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
        }
    }
}
