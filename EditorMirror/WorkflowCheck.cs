#if CHECK
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private void CheckLaunchSafety()
    {
        var target = new System.Drawing.Rectangle(25, 30, 600, 450);
        KvantLaunch.PlaceMirror(this, target);
        Require(Bounds == target && Form.ActiveForm == this, "place mirror above client journal");
        foreach (var args in new[] {
            new[] { "--together" }, new[] { "--observe" }, new[] { "--trial", "extra" },
            new[] { "--unknown" }, new[] { @"\\server\share\data.csv" }, new[] { @"\\?\C:\data.csv" },
            new[] { @"C:sample.csv" }, new[] { @"\file.csv" }, new[] { @"C:\file:second.csv" },
            new[] { @"C:\folder.\file.csv" }, new[] { @"C:\..\file.csv" }, new[] { @"C:\nul.csv" },
            new[] { Application.ExecutablePath }
        })
        {
            bool refused = false;
            try { Program.StartupFile(args); }
            catch (ArgumentException) { refused = true; }
            catch (IOException error) { refused = !(error is FileNotFoundException || error is DirectoryNotFoundException); }
            Require(refused, "reject unsupported startup arguments");
        }
        Require(Program.StartupFile(new[] { path }) == path, "open a local table");
        string test = path + ".csv";
        try
        {
            File.WriteAllText(test, "1");
            Require(Program.StartupFile(new[] { test }) == test, "open a local export");
            string digest;
            using (var stream = File.OpenRead(test)) digest = LaunchSafety.Digest(stream);
            using (LaunchSafety.Verified(test, digest))
            {
                bool locked = false;
                try { using (File.OpenWrite(test)) { } }
                catch (IOException) { locked = true; }
                Require(locked, "hold read lock through startup");
            }
            File.WriteAllText(test, "2");
            bool changed = false;
            try { using (LaunchSafety.Verified(test, digest)) { } }
            catch (InvalidDataException) { changed = true; }
            Require(changed, "refuse changed file before launch");
        }
        finally { if (File.Exists(test)) File.Delete(test); }
        Require(!KvantBridge.CloseJournal(Handle, -1), "ignore window from another process");
        Console.WriteLine("Passed startup argument, local path, file integrity, locking and window ownership checks.");
    }

    private void CheckRegression()
    {
        CheckLaunchSafety();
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
                test.RememberWatch();
                using (var again = new DemoWindow(temp, DemoTableFile.Open(temp),true))
                {
                    again.RunningCheck = true;
                    again.ResumeWatch();
                    Require(again.sourcePath == csv && again.sourceTimer.Enabled, "watch restored");
                    File.WriteAllText(csv,header.Replace("Название","Другое") + row);
                    again.PollSourceIfChanged();
                    again.PollSourceIfChanged();
                    Require(again.sourceStatus.Text.StartsWith("Ошибка импорта"), "watch layout protected");
                    File.WriteAllText(csv,header + row);
                    again.PollSourceIfChanged();
                    again.PollSourceIfChanged();
                    Require(again.lastSourceBytes != null, "watch recovered");
                    again.StopWatch();
                    Require(!File.Exists(temp + ".watch"), "forget watch");
                    using (var writer = new BinaryWriter(File.Create(temp + ".watch")))
                    {
                        writer.Write("KMwatch1");
                        writer.Write(@"\\server\share\data.csv");
                    }
                    again.ResumeWatch();
                    Require(again.sourcePath == null && !again.sourceTimer.Enabled &&
                        again.sourceStatus.Text.StartsWith("Автозагрузка остановлена"), "refuse remote autoreload");
                }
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
                    // Virtual cells read their values from the display model.
                    test.grid.Records[0] = test.grid.Records[0].WithValue("Name", value).WithValue(MirrorSource.SourceKey, "");
                    var text = (string)test.grid.GetClipboardContent().GetData(DataFormats.UnicodeText);
                    var record = MirrorSource.Parse(text).Single();
                    Require(record.Name == value && ExternalId(record) == "", "quoted clipboard without ID");
                }
            }
        }
        finally
        {
            foreach (string name in new[] {temp, temp + ".bak", temp + ".lock", temp + ".watch", csv})
                if (File.Exists(name)) File.Delete(name);
        }
        Console.WriteLine("Passed launcher binding, clipboard, ID-only, underflow and watcher regression checks.");
    }

    private static void JournalInput(DataGridView table, int line, int column, string text, bool invalid = false)
    {
        table.Focus();
        table.CurrentCell = table.Rows[line].Cells[column];
        Require(table.BeginEdit(true), "begin " + table.Columns[column].Name);
        ((TextBox)table.EditingControl).Text = text;
        bool accepted = table.EndEdit();
        if (invalid) table.CancelEdit();
        else Require(accepted, "commit " + table.Columns[column].Name);
        Application.DoEvents();
    }

    private static void CheckCapturedSeries()
    {
        const string text = "Дата;Время;Название;Элемент;С в образце;Размерность;СКО;ОСКО, %\r\n" +
            "01.01.2026;9:05:01;A;Cu;2;мг/л;1,41;70,5";
        var table = ExportTable.FromText(text);
        var map = new ExportMap(table,0);
        string[] fields;
        var old = map.Parse(table,out fields).Single();
        var reader = table.Series = new KvantBridge.SeriesReader();
        var stamp = new DateTime(2026,1,1,9,5,1);
        reader.Record(stamp,2,new[] {1d,3d},new[] {2,3});
        var row = map.Parse(table,out fields).Single();
        Require(row.Get(MirrorSource.SourceKey).Equals(old.Get(MirrorSource.SourceKey)) &&
            fields.Contains("Replicates") && fields.Contains("ReplicateNumbers") &&
            (string)row.Get("Replicates") == "1;3" && (string)row.Get("ReplicateNumbers") == "2;3" &&
            (double)row.Get("RSKO") == 70.5 && (double)row.Get("SKO") == 1.41, "attach original series without recalculation");
        var edited = JournalMath.Series(old,new[] {2d,2d});
        Require(MirrorSource.KeepLocal(old,edited,"Replicates") && MirrorSource.KeepLocal(old,edited,"ReplicateNumbers") &&
            !MirrorSource.KeepLocal(old,old,"Replicates"), "protect manual series on upgrade");
        using (var cell = new Bitmap(8,12))
        {
            var digits = new KvantBridge.CellReader();
            cell.SetPixel(2,2,Color.Black);
            Require(digits.ReadNumberCell(cell,1,7,1,10) == "." &&
                digits.ReadNumberCell(cell,3,7,1,10) == "", "pixel masks and empty cell");
            cell.SetPixel(2,4,Color.Black);
            foreach (Action invalid in new Action[] {
                () => reader.Record(stamp,3,new[] {1d,3d},new[] {1,2}),
                () => reader.Record(stamp,2,new[] {1d,3d},new[] {2,2}),
                () => reader.Attach(new Measurement[0],ref fields),
                () => reader.Attach(new[] {old.WithValue("DT",stamp.AddSeconds(1))},ref fields),
                () => reader.Attach(new[] {old.WithValue("Conc",3d)},ref fields),
                () => digits.ReadNumberCell(cell,0,8,0,12)
            })
            {
                bool blocked = false;
                try { invalid(); } catch (FormatException) { blocked = true; }
                Require(blocked, "reject ambiguous series or unreadable digit");
            }
        }
        Require(reader.Count == 1 && reader.Measurements == 2, "rejected series not stored");
    }

    private static void CheckJournalEditing()
    {
        string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".kvantdemo");
        try
        {
            var data = DemoTableFile.Create(temp, new Measurement[0]);
            const string headers = "Дата;Время;Название;Элемент;С в образце;Размерность;СКО;ОСКО, %;С в пробе;Размерность;Метод;Методика;Калибровка";
            string csv = "ID;" + headers + "\r\n" +
                "101;02.04.2026;9:11:47;A;Pb;0,0998;мг/л;0,004;4,0255;;;Абсорбция;Контроль;Пример\r\n" +
                "102;01.04.2026;9:11:47;B;Pb;0,125;мг/л;;;;;Абсорбция;Контроль;Пример\r\n";
            Require(MirrorSource.Import(data, csv) == 2, "journal fixture");
            data.Save();
            const string pairs = "FreeMeasure_ID;Ord;Conc\r\n101;2;3\r\n102;1;8\r\n101;1;1";
            var report = ReadSeriesReport(ExportTable.FromText(pairs),data.SourceRows.Values);
            int first = data.SourceRows.Values.Single(r => ExternalId(r) == "101").Id;
            Require(report.Count == 2 && report[first].SequenceEqual(new[] {1d,3d}),"series report by ID");
            const string dated = "Дата;Время;Название;Элемент;N;Концентрация\r\n02.04.2026;9:11:47;A;Pb;1;0,2";
            Require(ReadSeriesReport(ExportTable.FromText(dated),data.SourceRows.Values)[first][0] == 0.2,"series by date");
            foreach (var invalid in new[]{ pairs.Replace("101;2","101;3"), pairs.Replace("101;2","101;1"),
                pairs.Replace("102;1","999;1"), dated.Replace("Pb","Fe") })
            {
                bool blocked = false;
                try { ReadSeriesReport(ExportTable.FromText(invalid),data.SourceRows.Values); }
                catch(FormatException) { blocked = true; }
                Require(blocked, "invalid series report");
            }
            int id;
            using (var test = new DemoWindow(temp, data, true, "ПРОВЕРКА"))
            {
                test.RunningCheck = true;
                test.Show();
                Application.DoEvents();
                var journal = test.grid;
                Require(journal.RowTemplate.Height == 18 && test.series.RowTemplate.Height == 21 &&
                    journal.RowHeadersWidth == 12 && test.series.Columns["N"].Width == 61,
                    "classic journal grid dimensions");
                Require(!KvantBridge.CloseJournal(test.Handle,System.Diagnostics.Process.GetCurrentProcess().Id),
                    "never dismiss an unrelated window");
                var columns = journal.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToArray();
                Require(columns.Select(c => c.HeaderText).SequenceEqual(headers.Split(';')) &&
                    columns.All(c => !c.ReadOnly), "13 editable journal columns");
                id = (int)journal.Rows[0].Cells[0].Value;
                var original = data.SourceRows[id];
                var other = data.SourceRows.Values.Single(r => r.Id != id);
                JournalInput(journal, 0, journal.Columns["DT"].Index, "03.04.2026");
                Require(test.SelectedRecord().Timestamp == new DateTime(2026, 4, 3, 9, 11, 47), "date preserves time");
                JournalInput(journal, 0, journal.Columns["Time"].Index, "8:45:16");
                Require(test.SelectedRecord().Timestamp == new DateTime(2026, 4, 3, 8, 45, 16), "time preserves date");
                var toggle = test.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<CheckBox>())
                    .Single(c => c.AccessibleName == "Нижняя панель");
                var bottom = test.Controls.OfType<StatusStrip>().Single();
                Require(!toggle.Checked && !bottom.Visible, "classic journal without status bar");
                toggle.Checked = true;
                Require(bottom.Visible, "bottom panel visible");
                toggle.Checked = false;
                Require(!bottom.Visible && test.series.Visible && toggle.Visible, "hide only bottom panel");
                toggle.Checked = true;
                Require(bottom.Visible && test.series.Rows.Count == 0, "restore bottom panel, no empty replicate");
                var add = test.series.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(i => i.Text == "Добавить строку");
                add.PerformClick();
                Require(test.series.Rows.Count == 1 && test.series.IsCurrentCellInEditMode, "start editing new replicate");
                ((TextBox)test.series.EditingControl).Text = "1";
                var editor = (TextBox)test.series.EditingControl;
                var escape = Message.Create(editor.Handle, 0x100, (IntPtr)Keys.Escape, IntPtr.Zero);
                editor.PreProcessMessage(ref escape);
                Application.DoEvents();
                Require(test.series.Rows.Count == 0, "cancel empty replicate");
                add.PerformClick();
                journal.Focus();
                Application.DoEvents();
                Require(test.series.Rows.Count == 0, "leave empty replicate");
                foreach (string value in new[] { "0,0964", "0,0988", "0,1043" })
                {
                    add.PerformClick();
                    ((TextBox)test.series.EditingControl).Text = value;
                    Require(test.series.EndEdit(), "commit new replicate");
                    Application.DoEvents();
                }
                Require(test.series.Rows.Count == 3 && test.infoLine.Text == "", "only filled replicates");
                var calculated = test.SelectedRecord();
                JournalInput(test.series, 1, 1, "");
                Require(test.series.Rows.Count == 2 && Equals(test.SelectedRecord().Get("Replicates"),"0.0964;0.1043"),
                    "cleared replicate removed");
                test.UndoLocal();
                Require(test.series.Rows.Count == 3 && calculated.HasSameValues(test.SelectedRecord()), "restore cleared replicate");
                Require(Math.Abs((double)calculated.Get("Conc") - 0.09983333333333333) < 1e-14 &&
                    Math.Abs((double)calculated.Get("SKO") - 0.004050102879351752) < 1e-14 &&
                    Math.Abs((double)calculated.Get("RSKO") - 4.056864319884894) < 1e-11, "parallel mean and sample SD/RSD");
                Require(DiffersAtFourPlaces(original,calculated) && !DiffersAtFourPlaces(calculated,calculated), "series comparison");
                var clipboard = (string)journal.GetClipboardContent().GetData(DataFormats.UnicodeText);
                Require(Equals(MirrorSource.Parse(clipboard).Single().Get("Replicates"), calculated.Get("Replicates")),
                    "copy parallel results");
                JournalInput(test.series, 0, 1, "не число", true);
                Require(calculated.HasSameValues(test.SelectedRecord()), "invalid replicate rejected");
                JournalInput(journal, 0, journal.Columns["Conc"].Index, "не число", true);
                Require(calculated.HasSameValues(test.SelectedRecord()), "invalid concentration rejected");
                JournalInput(journal, 0, journal.Columns["Conc"].Index, "0,15");
                var manual = test.SelectedRecord();
                Require(Equals(manual.Get("ManualResult"), true) && Equals(manual.Get("Conc"), 0.15) &&
                    Equals(manual.Get("Replicates"), calculated.Get("Replicates")), "manual result keeps series");
                JournalInput(test.series, 0, 1, "0.09640");
                Require(manual.HasSameValues(test.SelectedRecord()), "equivalent replicate keeps manual result");
                test.Recalculate();
                Require(calculated.HasSameValues(test.SelectedRecord()), "recalculate");
                test.UndoLocal();
                Require(manual.HasSameValues(data.Session.GetRow(id)), "undo recalculation");
                test.UndoLocal();
                Require(calculated.HasSameValues(data.Session.GetRow(id)) &&
                    other.HasSameValues(data.Session.GetRow(other.Id)), "independent series per row");
                test.SetView(true);
                Require(journal.ReadOnly && test.series.ReadOnly && original.HasSameValues(test.SelectedRecord()),
                    "read-only original");
                test.SetView(false);
                test.Save();
                test.Close();
                var reopened = DemoTableFile.Open(temp);
                Require(calculated.HasSameValues(reopened.Session.GetRow(id)) && original.HasSameValues(reopened.SourceRows[id]),
                    "journal values on disk");
                var blank = other.WithValue("IsBlank", true).WithValue("Conc", 0.125);
                var sample = original.WithValue("Conc", 1.125).WithValue("ProbaConc", 8.0);
                Require(!Compatible(sample.WithValue("Element", "Fe"), blank) &&
                    !Compatible(sample.WithValue("Razm", "мкг/л"), blank), "blank compatibility");
                var corrected = AttachValue(sample, blank);
                var overridden = test.EditCell(test.EditCell(corrected, "ProbaConc", "42"), "ProbaRazm", "мкг/л");
                var reset = JournalMath.Prepare(overridden.WithValue("BlankConc", null));
                Require(Equals(reset.Get("ProbaConc"), 42d) && Equals(reset.Get("ProbaRazm"), "мкг/л"),
                    "retain manual sample fields when disabling a correction");
                var prepared = JournalMath.Prepare(corrected.WithValue("Volume", 10d).WithValue("Amount", 5d)
                    .WithValue("AmountUnit", "г").WithValue("Dilution", 3d));
                Require(Equals(prepared.Get("ProbaConc"), 6d) && Equals(prepared.Get("ProbaRazm"), "мг/кг") &&
                    Equals(JournalMath.Prepare(corrected.WithValue("BlankConc", null)).Get("ProbaConc"), 8d),
                    "blank snapshot, preparation and original recovery");
                var expected = new[] {0.0964, 0.0988, 0.1043};
                string fromExcel = "1\t0,0964\r\n2\t0,0988\r\n3\t0,1043\r\n";
                Require(JournalMath.ClipboardValues(fromExcel).SequenceEqual(expected) &&
                    JournalMath.ClipboardValues("N\tКонцентрация\r\n" + fromExcel).SequenceEqual(expected) &&
                    JournalMath.ClipboardValues("Концентрация\n0,0964\n0,0988\n0,1043\n").SequenceEqual(expected),
                    "exclude ordinals from pasted determinations");
                foreach (string invalid in new[] {"1\t2", "1\t2\n3\t4", "1\t2\t3\n2\t3\t4", "1\t2\n2\t"})
                {
                    bool blocked = false;
                    try { JournalMath.ClipboardValues(invalid); }
                    catch (FormatException) { blocked = true; }
                    Require(blocked, "reject ambiguous clipboard matrix");
                }
                var single = JournalMath.Series(original, new[] { 1.0 });
                var zero = JournalMath.Series(original, new[] { -1.0, 1.0 });
                var same = JournalMath.Series(original, new[] { 3.0, 3.0 });
                Require(single.Get("SKO") == null && single.Get("RSKO") == null &&
                    zero.Get("RSKO") == null && Math.Abs((double)zero.Get("SKO") - Math.Sqrt(2)) < 1e-14 &&
                    Equals(same.Get("SKO"), 0.0) && Equals(same.Get("RSKO"), 0.0), "parallel boundary cases");
            }
            Console.WriteLine("Passed journal editing, series, validation, undo, original and persistence checks.");
        }
        finally
        {
            foreach (string name in new[] { temp, temp + ".bak", temp + ".lock" })
                if (File.Exists(name)) File.Delete(name);
        }
    }

    private void CheckWorkflow()
    {
        CheckRegression();
        CheckCapturedSeries();
        CheckJournalEditing();
        CheckJournalOutput();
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
