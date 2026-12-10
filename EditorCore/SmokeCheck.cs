using System;
using System.Collections.Generic;
using System.Linq;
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
        Console.WriteLine("Editor core checks passed.");
    }
}
