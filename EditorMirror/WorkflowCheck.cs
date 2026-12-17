#if CHECK
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private void CheckWorkflow()
    {
        using (var bitmap = new Bitmap(360, 27))
        {
            var random = new Random(12);
            for (int y = 4; y < 23; y++)
                for (int x = 0; x < 354; x++)
                    bitmap.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
            var expected = new byte[354 * 19];
            int pos = 0;
            for (int y = 4; y < 23; y++)
                for (int x = 0; x < 354; x++)
                    expected[pos++] = (byte)(bitmap.GetPixel(x, y).GetBrightness() < 0.45f ? 1 : 0);
            Require(expected.SequenceEqual(KvantBridge.ToolbarMask(bitmap)), "toolbar mask");
        }
        const string header = "ID;Дата;Название;Элемент;В образце\r\n";
        var csv = header + String.Concat(Enumerable.Range(1, 249).Select(i =>
            (10000 + i) + ";12.12.2026;Образец " + i + ";Cu;1,2501\r\n"));
        string copy = path + ".copy.kvantdemo";
        int start = file.SourceRows.Count;
        try
        {
            using (var preview = new ImportPreview(ExportTable.FromText(csv), "Проверка", false, file))
            {
                preview.ValidateRows();
                Require(preview.Comparison(file).Contains("Новых — 249") && file.SourceRows.Count == start, "dry run");
                Require(CommitImport(preview.Records, preview.Supplied) == 249 &&
                    CommitImport(preview.Records, preview.Supplied) == 0, "249 rows, repeat");
            }
            SetView(false);
            search.Text = "Образец ";
            Require(filterTimer.Enabled, "search is deferred");
            RefreshRows();
            Require(grid.Rows.Count == 249, "filtered grid");
            grid.ClearSelection();
            grid.Rows[0].Selected = grid.Rows[248].Selected = true;
            var text = (string)grid.GetClipboardContent().GetData(DataFormats.UnicodeText);
            Require(text.Contains("ID источника") && text.Contains("10001") && text.Contains("10249") &&
                text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Length == 3, "copy with ID");
            SetView(true);
            Require(SelectedIds().Length == 2, "selection retained");
            SetView(false);
            int[] ids = SelectedIds();
            file.Session.Edit(new[] { ids[0] }, "DT", new DateTime(2027, 1, 1), "Сортировка");
            RefreshRows();
            Require((int)grid.Rows[0].Cells[0].Value == ids[0], "sort after date edit");
            file.Session.Undo("Возврат даты");
            differences.Checked = true;
            Require(grid.Rows.Count == 0, "difference filter before edit");
            file.Session.Edit(ids, "Name", "Правка", "Групповая правка");
            search.Clear();
            element.Text = "Cu";
            RefreshRows();
            Require(ids.All(i => grid.Rows.Cast<DataGridViewRow>().Any(r => (int)r.Cells[0].Value == i)), "difference filter");
            file.Session.Delete(new[] { ids[0] }, "Удаление");
            file.Session.RevertRows(ids.Select(i => file.SourceRows[i]), "Возврат");
            Require(ids.All(i => file.Session.View().Single(r => r.Id == i).HasSameValues(file.SourceRows[i])), "revert");
            file.Session.Undo("Отмена возврата");
            Require(!file.Session.View().Any(r => r.Id == ids[0]), "undo revert");
            file.Session.Undo("Отмена удаления");
            file.SaveCopy(copy);
            var backup = DemoTableFile.Open(copy);
            Require(backup.SourceRows.Count == start + 249 && backup.History().First().Reason == "Отмена удаления"
                && backup.Session.View().Count(r => r.Name == "Правка") == 2 && IsDirty, "independent copy");
            bool rejected = false;
            try { file.SaveCopy(copy); } catch (IOException) { rejected = true; }
            Require(rejected, "do not replace copy");
            ResetFilters();
            Save();
            file = DemoTableFile.Open(path);
            savedCount = 0;
            Require(HistoryRows().Count(r => r[5] == "Групповая правка") == 2, "history after reopen");
            string delta = header + "10001;12.12.2026;Новый;Cu;4,5\r\n";
            using (var preview = new ImportPreview(ExportTable.FromText(delta), "Проверка", false, file))
            {
                preview.ValidateRows();
                Require(preview.Comparison(file).Contains("Конфликтов в ячейках — 1"), "conflict");
                Require(CommitImport(preview.Records, preview.Supplied) == 1, "delta");
                int key = file.SourceRows.Values.Single(r => ExternalId(r) == "10001").Id;
                var local = file.Session.View().Single(r => r.Id == key);
                Require(local.Name == "Правка" && (double)local.Get("Conc") == 4.5, "cell merge");
                file = file.RestoreBackup("Проверка восстановления");
                savedCount = 0;
                local = file.Session.View().Single(r => r.Id == key);
                Require(file.SourceRows[key].Name == "Образец 1" && local.Name == "Правка" &&
                    (double)local.Get("Conc") == 1.2501, "backup source and local");
                Require(HistoryRows(new System.Collections.Generic.HashSet<int> { key }).Any(r =>
                    r[5].StartsWith("Восстановление источника") && r[3] == "Новый" && r[4] == "Образец 1"),
                    "restored source audit");
                var other = DemoTableFile.Open(path);
                other.Session.Edit(new[] { key }, "Name", "Другое окно", "Параллельная запись");
                other.Save();
                rejected = false;
                try { CommitImport(preview.Records, preview.Supplied); }
                catch (IOException) { rejected = true; }
                Require(rejected && !IsDirty && file.SourceRows[key].Name == "Образец 1" &&
                    DemoTableFile.Open(path).Session.View().Single(r => r.Id == key).Name == "Другое окно", "stale writer");
            }
            rejected = false;
            try { MirrorSource.Import(file, csv + delta.Substring(header.Length)); }
            catch (FormatException) { rejected = true; }
            Require(rejected && !IsDirty && file.SourceRows.Count == start + 249, "duplicate ID");
            Console.WriteLine("Passed 249-row import, copy, edits, history, merge, restore and concurrent save checks.");
        }
        finally
        {
            foreach (var name in new[] { copy, copy + ".lock" })
                if (File.Exists(name)) File.Delete(name);
        }
    }
}
#endif
