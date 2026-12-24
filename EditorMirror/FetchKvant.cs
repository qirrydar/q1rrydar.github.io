using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    internal bool FetchingJournal { get; private set; }

    private void FetchKvant(bool allDates)
    {
        if (FetchingJournal) return;
        FetchingJournal = true;
        try { ImportJournal(allDates); }
        finally { FetchingJournal = false; }
    }

    private void ImportJournal(bool allDates)
    {
        if (IsDirty) throw new InvalidOperationException("Сначала сохраните локальные изменения.");
        if (Type.GetTypeFromProgID("Excel.Application") == null)
            throw new InvalidOperationException("Для экспорта нужен Excel. Если есть готовая выгрузка, нажмите «Загрузить файл».");
        ExportTable table;
        using (var client = KvantLaunch.RequireClient(ClientPath, BoundClient))
            table = WaitForKvant(allDates, client);
        if (table == null) return;
        var map = new ExportMap(table, 0);
        string[] fields;
        var rows = map.Parse(table, out fields);
        if (!map.Fields.Contains("ID") && file.SourceRows.Count != 0)
        {
            var old = file.SourceRows.Values;
            if (old.Any(r => ExternalId(r) != ""))
                throw new InvalidOperationException("Выгрузка без ID. Для неё откройте «Копии» → «Создать пустую таблицу», чтобы не смешать её с записями с ID.");
            if (!map.Fields.Contains("Time") && old.Any(r => r.Timestamp.HasValue && r.Timestamp.Value.TimeOfDay != TimeSpan.Zero))
                throw new InvalidOperationException("КВАНТ не передал время. Включите «Вид» → «Время» и повторите. Таблица не изменена.");
            if (!map.Fields.Contains("SKO") && old.Any(r => r.Get("SKO") != null))
                throw new InvalidOperationException("КВАНТ не передал СКО. Включите «Вид» → «абс. СКО» и повторите. Таблица не изменена.");
        }
        var match = ImportPreview.Resolve(this,file,rows,allDates);
        var comparison = ImportPreview.Compare(file, rows, fields, map.Fields.Contains("ID"),match);
        if (table.Series != null) comparison = "Параллельных определений — " + table.Series.Measurements +
            " · Строк с сериями — " + table.Series.Count + Environment.NewLine + comparison;
        var warning = "";
        if (!map.Fields.Contains("Time")) warning += "\nВремя отсутствует. Для точных дат включите «Вид» → «Время».";
        if (MessageBox.Show(this, table.Sheet + "\n" + comparison + warning +
            (allDates ? "\n\nЗагрузить все полученные строки в зеркало?" : "\n\nЗагрузить текущую выборку в зеркало?"), "Получить из КВАНТ · Сверка",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        SetSource(null);
        ApplyExport(rows, fields, "КВАНТ · Excel",match);
        if (table.Series != null) sourceStatus.Text = "Получено определений — " + table.Series.Measurements;
        SetView(true);
    }

    private ExportTable WaitForKvant(bool allDates, Process client)
    {
        using (var dialog = new Form { Text = "Получить из КВАНТ", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(480, 150), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
        using (var worker = new System.ComponentModel.BackgroundWorker { WorkerReportsProgress = true, WorkerSupportsCancellation = true })
        using (var poll = new Timer { Interval = 850 })
        {
            var label = new Label { Left = 16, Top = 14, Width = 444, Height = 62,
                Text = allDates ? "Открываю дежурную таблицу. Выбираю все даты и элементы." : "Запрашиваю все образцы текущей выборки. Фильтры КВАНТ сохранятся." };
            var bar = new ProgressBar { Left = 16, Top = 78, Width = 444, Height = 10, Style = ProgressBarStyle.Marquee };
            var cancel = new Button { Left = 340, Top = 103, Width = 120, Height = 30, Text = "Отмена", DialogResult = DialogResult.Cancel };
            dialog.Controls.AddRange(new Control[] {label, bar, cancel});
            dialog.CancelButton = cancel;
            ExportTable last = null;
            Exception failure = null, lastReadError = null;
            var clock = new Stopwatch();
            System.Collections.Generic.HashSet<int> previous = null;
            var seriesReader = allDates ? new KvantBridge.SeriesReader() : null;
            worker.DoWork += delegate(object sender,System.ComponentModel.DoWorkEventArgs e) {
                try
                {
                    e.Result = KvantBridge.Start(client.Id,allDates,seriesReader,delegate(int current,int total) {
                        if (client.HasExited) throw new InvalidOperationException("КВАНТ закрыт. Импорт остановлен.");
                        if (worker.CancellationPending) throw new OperationCanceledException();
                        if (current > 0) worker.ReportProgress(100*current/total,
                            "Читаю параллельные определения · Строка " + current + " из " + total +
                            "\nНе переключайте строки и не сворачивайте КВАНТ.");
                    });
                }
                catch (OperationCanceledException) { e.Cancel = true; }
            };
            worker.ProgressChanged += delegate(object sender,System.ComponentModel.ProgressChangedEventArgs e) {
                if (worker.CancellationPending) return;
                bar.Style = ProgressBarStyle.Continuous;
                bar.Value = e.ProgressPercentage;
                label.Text = (string)e.UserState;
            };
            worker.RunWorkerCompleted += delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e) {
                if (!cancel.Enabled || e.Cancelled) { dialog.Close(); return; }
                if (e.Error != null) { failure = e.Error; dialog.Close(); return; }
                previous = (System.Collections.Generic.HashSet<int>)e.Result;
                bar.Style = ProgressBarStyle.Marquee;
                label.Text = "Ожидаю новую книгу Excel. Отмена остановит ожидание.";
                clock.Start();
                poll.Start();
            };
            dialog.FormClosing += delegate(object sender,FormClosingEventArgs e) {
                if (!worker.IsBusy) return;
                e.Cancel = true;
                cancel.Enabled = false;
                label.Text = "Останавливаю чтение…";
                worker.CancelAsync();
            };
            dialog.Shown += delegate { worker.RunWorkerAsync(); };
            poll.Tick += delegate {
                poll.Stop();
                try
                {
                    if (client.HasExited) throw new InvalidOperationException("КВАНТ закрыт. Импорт остановлен.");
                    var sheet = KvantBridge.NewSheet(previous);
                    if (KvantBridge.Stable(last, sheet))
                    {
                        last.Series = seriesReader;
                        dialog.DialogResult = DialogResult.OK;
                        return;
                    }
                    last = sheet;
                    if (sheet != null) label.Text = "Читаю новую книгу Excel. Строк с заголовком — " + sheet.Rows.Count;
                }
                catch (Exception ex)
                {
                    last = null;
                    lastReadError = ex.GetBaseException();
                    if (ex is InvalidOperationException) { failure = ex; dialog.Close(); return; }
                }
                if (clock.Elapsed.TotalSeconds >= 45)
                {
                    failure = new InvalidOperationException("Не получена готовая таблица КВАНТ. Если выгрузка открылась, проверьте её и нажмите «Лист Excel»." +
                        (lastReadError == null ? "" : "\n" + lastReadError.Message));
                    dialog.Close();
                }
                else poll.Start();
            };
            if (dialog.ShowDialog(this) == DialogResult.OK) return last;
            if (failure != null) throw failure;
            return null;
        }
    }
}
