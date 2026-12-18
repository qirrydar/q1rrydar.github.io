#if CHECK
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private void CheckRegression()
    {
        string key = "KvantMirror.Check." + Guid.NewGuid().ToString("N");
        string client = Path.Combine(Path.GetTempPath(), "kvant4.exe");
        Require(KvantLaunch.SetProp(Handle, key, new IntPtr(1)), "register check window");
        bool rejected = false;
        try { KvantLaunch.RestoreMirror(key, client); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected, "refuse joint launch over unbound mirror");
        BindClient(client);
        Require(KvantLaunch.RestoreMirror(key, client), "same client");
        BindClient(null);

        rejected = false;
        try { MirrorSource.ParseNumber("-1,02E-400"); }
        catch (FormatException) { rejected = true; }
        Require(rejected && (double)MirrorSource.ParseNumber("0E-40") == 0, "underflow");

        string temp = path + ".qa.kvantdemo";
        string csv = temp + ".csv";
        const string header = "ID;Дата;Название;Элемент;В образце\r\n";
        const string row = "1;12.12.2026;A;Cu;1,25\r\n";
        try
        {
            var data = DemoTableFile.Create(temp, new Measurement[0]);
            using (var test = new DemoWindow(temp, data, true))
            {
                test.RunningCheck = true;
                File.WriteAllText(csv, header + row);
                test.SetSource(csv);
                test.PollSourceIfChanged();
                File.WriteAllText(csv, header + "2;12.12.2026;B;Cu;2\r\n1;;;;\r\n");
                test.PollSourceIfChanged();
                test.PollSourceIfChanged();
                Require(test.sourceStatus.Text.StartsWith("Ошибка импорта") &&
                    DemoTableFile.Open(temp).Session.View().Single().Name == "A", "atomic rejection of ID-only row");
                test.SetSource(null);
                File.WriteAllText(csv, header + row);
                test.SetSource(csv);
                test.PollSourceIfChanged();
                test.Enabled = false;
                File.WriteAllText(csv, header + row.Replace("A", "Updated"));
                test.PollSourceIfChanged();
                test.Enabled = true;
                test.PollSourceIfChanged();
                test.PollSourceIfChanged();
                Require(test.file.Session.View().Single().Name == "Updated", "watch after disabled window");
                test.SetSource(null);
                test.grid.SelectAll();
                foreach (string value in new[] { "X\tY", "\"X\"", "X\r\nY" })
                {
                    test.grid.Rows[0].Cells["Name"].Value = value;
                    test.grid.Rows[0].Cells["Origin"].Value = "";
                    var text = (string)test.grid.GetClipboardContent().GetData(DataFormats.UnicodeText);
                    var record = MirrorSource.Parse(text).Single();
                    Require(record.Name == value && ExternalId(record) == "", "quoted clipboard without ID");
                }
            }
        }
        finally
        {
            foreach (string name in new[] {temp, temp + ".bak", temp + ".lock", csv})
                if (File.Exists(name)) File.Delete(name);
        }
        Console.WriteLine("Passed launcher binding, clipboard, ID-only, underflow and watcher regression checks.");
    }

    private void CheckWorkflow()
    {
        CheckRegression();
        var client = Controls.OfType<ToolStrip>().SelectMany(s => s.Items.OfType<ToolStripSplitButton>())
            .Single(b => b.Text == "КВАНТ");
        Require(client.DropDownItems.Count == 2, "launch and import help");
        Require(KvantLaunch.SetProp(Handle, "KvantMirror.Check." + path, new IntPtr(1)) &&
            KvantLaunch.RestoreMirror("KvantMirror.Check." + path), "activate existing mirror");
        bool wrongClient = false;
        try { KvantLaunch.Validate(Application.ExecutablePath); }
        catch (FileNotFoundException) { wrongClient = true; }
        Require(wrongClient, "reject wrong program");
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
