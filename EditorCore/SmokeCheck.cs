using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Kvant.Editor;

internal static class SmokeCheck
{
    private static readonly DateTime Morning = new DateTime(2026, 12, 9, 8, 30, 0);
    private static readonly DateTime Evening = new DateTime(2026, 12, 9, 19, 30, 0);
    private const double Original = 1.2345678901234567;

    private static Measurement Example(int id, DateTime? timestamp, string element)
    {
        return new Measurement(id, new Dictionary<string, object>
        {
            { "DT", timestamp }, { "Name", "Учебная запись " + id },
            { "Element", element }, { "Conc", Original }, { "Method", (short)7 }
        });
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }

    private static void RequireOrder(EditorSession session, params int[] expected)
    {
        Require(session.View().Select(row => row.Id).SequenceEqual(expected), "Wrong row order.");
    }

    private static void Main()
    {
        var records = new[]
        {
            Example(8, Evening, "Cu"), Example(2, null, "Fe"),
            Example(9, new DateTime(2025, 12, 31, 23, 59, 59), "Fe"),
            Example(4, Morning, "Cu"), Example(3, Evening, "Fe")
        };
        var session = new EditorSession(records);
        RequireOrder(session, 3, 8, 4, 9, 2);
        Require(session.View("УЧЕБНАЯ", "cu", Morning, Morning).Count == 2, "Wrong filters.");

        session.Edit(new[] { 4 }, "DT", Evening.AddDays(1), "Date correction");
        RequireOrder(session, 4, 3, 8, 9, 2);
        session.Add(Example(12, Evening.AddDays(2), "Cu"), "Add example");
        RequireOrder(session, 12, 4, 3, 8, 9, 2);

        int auditCount = session.Audit.Count;
        try
        {
            session.Edit(new[] { 3, 999 }, "Conc", 9.0, "Invalid batch");
            throw new InvalidOperationException("Accepted unknown ID.");
        }
        catch (KeyNotFoundException)
        {
            Require(session.Audit.Count == auditCount && session.ChangedCount == 2,
                "A failed batch changed the session.");
        }

        session.Edit(new[] { 8, 3, 8 }, "Conc", 9.0, "Batch correction");
        var entry = session.Audit.Last();
        Require(entry.Reason == "Batch correction" && entry.UtcTime.Kind == DateTimeKind.Utc &&
            entry.Changes.Count == 2 && (double)entry.Changes[0].After.Get("Conc") == 9.0 &&
            (short)entry.Changes[0].After.Get("Method") == 7 &&
            BitConverter.DoubleToInt64Bits((double)entry.Changes[0].Before.Get("Conc")) ==
                BitConverter.DoubleToInt64Bits(Original), "Audit or original values are wrong.");
        session.Undo("Undo batch");
        Require(session.ChangedCount == 2 && session.Audit.Last().Reason == "Undo batch",
            "Undo lost an audit entry or did not revert the batch.");

        session.Delete(new[] { 9 }, "Delete example");
        Require(session.Audit.Last().Changes[0].After == null && session.ChangedCount == 3,
            "Deletion was not captured.");
        session.RestoreOriginal("Restore source values");
        RequireOrder(session, 3, 8, 4, 9, 2);
        Require(session.ChangedCount == 0 && session.Audit.Last().Changes.Count == 3,
            "Restore did not restore the full source snapshot.");
        session.Undo("Undo restore");
        RequireOrder(session, 12, 4, 3, 8, 2);
        Require(session.ChangedCount == 3, "Undo restore did not reinstate edits.");

        CheckPersistence(records);
        Console.WriteLine("Editor core checks passed.");
    }

    private static void CheckRevision(string path)
    {
        var fields = Example(1, Morning, "Cu").CopyFields();
        fields["KvantSourceKey"] = "id:1";
        fields["Name"] = new string('a', 20000) + " & < >\r\n";
        var file = DemoTableFile.Create(path, new[] { new Measurement(1, fields) });
        Require(ReferenceEquals(file.SourceRows[1], file.Session.GetRow(1)), "Unmodified snapshot was duplicated.");
        file.Session.Edit(new[] { 1 }, "Name", "edited", "first");
        file.Save();
        // Simulate an older document that stored the source only in its history.
        var doc = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        doc.Root.Element("source").Remove();
        using (var writer = System.Xml.XmlWriter.Create(path, new System.Xml.XmlWriterSettings {
            NewLineHandling = System.Xml.NewLineHandling.Entitize }))
            doc.Save(writer);
        file = DemoTableFile.Open(path);
        file.Session.Edit(new[] { 1 }, "Name", "second", "next");
        file.Save();
        var reopened = DemoTableFile.Open(path);
        var history = reopened.History().ToArray();
        Require(reopened.Session.GetRow(1).Name == "second" && reopened.SourceRows[1].Name == (string)fields["Name"] &&
            history.Length == 2 && history[0].Reason == "next" && history[1].Changes[0].Before.Name == (string)fields["Name"],
            "A streaming save changed the source or lost history.");
        var external = File.ReadAllBytes(path);
        external[external.Length - 1] = (byte)' ';
        File.WriteAllBytes(path, external);
        try { reopened.Save(); throw new InvalidOperationException("Missed same-size external edit."); }
        catch (IOException) { Require(File.ReadAllBytes(path).SequenceEqual(external), "Overwrote external edit."); }
    }

    private static void CheckPersistence(Measurement[] records)
    {
        string directory = Path.Combine(Path.GetTempPath(), "kvant-demo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "check.kvantdemo");
        try
        {
            CheckRevision(Path.Combine(directory, "history.kvantdemo"));
            var file = DemoTableFile.Create(path, records);
            var outdated = DemoTableFile.Open(path);
            string name = "Учебная проба\r\n  ";
            file.Session.Edit(new[] { 3 }, "Name", name, "Change name");
            file.Save();
            file.Save();
            var reopened = DemoTableFile.Open(path);
            var row = reopened.Session.View().First();
            Require(row.Name == name && row.Timestamp == Evening &&
                BitConverter.DoubleToInt64Bits((double)row.Get("Conc")) ==
                BitConverter.DoubleToInt64Bits(Original), "Save changed field values.");
            Require(File.Exists(path + ".bak"), "Previous file was not backed up.");
            outdated.Session.Delete(new[] { 4 }, "Stale edit");
            try
            {
                outdated.Save();
                throw new InvalidOperationException("Accepted a stale save.");
            }
            catch (IOException)
            {
                Require(DemoTableFile.Open(path).Session.View().Count == records.Length,
                    "Stale save changed the file.");
            }

            var restored = DemoTableFile.RestorePrevious(path, "Restore example");
            Require(restored.Session.View().First().Name == records.Last().Name, "Backup restore failed.");
            var audit = XDocument.Load(path).Root.Element("audit").Elements("entry").ToList();
            Require(audit.Count == 2 && (string)audit[0].Element("reason") == "Change name" &&
                (string)audit[1].Element("reason") == "Restore example",
                "Restore lost history or save duplicated it.");
            Require(DemoTableFile.RestorePrevious(path, "Return to edited version")
                .Session.View().First().Name == name, "Replaced version was not backed up.");
            var backup = File.ReadAllBytes(path + ".bak");
            File.WriteAllText(path, "<broken");
            Require(DemoTableFile.OpenOrRecover(path, delegate { return false; }) == null &&
                File.ReadAllText(path) == "<broken", "Cancelled recovery modified the table.");
            var recovered = DemoTableFile.RestorePrevious(path, "Recover damaged primary");
            Require(recovered.Session.View().First().Name == records.Last().Name &&
                File.ReadAllBytes(path + ".bak").SequenceEqual(backup) &&
                File.ReadAllText(Directory.GetFiles(directory, "*.damaged").Single()) == "<broken",
                "Recovery did not preserve the damaged file or backup.");
            File.Delete(path);
            Require(DemoTableFile.OpenOrRecover(path, damaged => damaged == null).Session.View().Count == records.Length,
                "Missing primary was not recovered.");
            File.WriteAllText(path, "<broken");
            File.WriteAllText(path + ".bak", "<broken-backup");
            try
            {
                DemoTableFile.OpenOrRecover(path, delegate { throw new Exception("Offered invalid backup."); });
                throw new Exception("Accepted invalid backup.");
            }
            catch (System.Xml.XmlException) { Require(File.ReadAllText(path) == "<broken", "Overwrote damaged primary."); }
        }
        finally
        {
            // The test owns this unique directory. It only creates files directly inside it.
            foreach (string file in Directory.GetFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }
    }
}
