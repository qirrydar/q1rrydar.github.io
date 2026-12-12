using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool check = args.Length == 1 && args[0] == "--check-ui";
        bool checkMirror = args.Length == 1 && args[0] == "--check-mirror";
#if MIRROR
        bool mirror = !check;
#else
        bool mirror = checkMirror;
#endif
        string path = null;
        try
        {
            if (check || checkMirror)
                path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".kvantdemo");
            else if (mirror)
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KvantMirror");
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, "Table.kvantdemo");
            }
            else path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Учебная таблица.kvantdemo");

            DemoTableFile table = File.Exists(path) ? DemoTableFile.Open(path) :
                DemoTableFile.Create(path, mirror ? new Measurement[0] : new[] {
                    Example(1, new DateTime(2026, 12, 9, 8, 30, 0), "Cu", 1.2345678901234567),
                    Example(2, new DateTime(2026, 12, 10, 14, 15, 0), "Fe", 2.5),
                    Example(3, new DateTime(2026, 12, 10, 9, 10, 0), "Cu", 0.125)
                });
            using (var window = new DemoWindow(path, table, mirror))
            {
                if (check || checkMirror)
                {
                    int result = 1;
                    window.Shown += delegate
                    {
                        window.BeginInvoke(new MethodInvoker(delegate
                        {
                            try
                            {
                                if (checkMirror ? window.CheckMirror() :
                                    window.CheckVisibleRows() && window.CheckCopySelection() &&
                                    window.CheckDemoEdit() && window.Controls.OfType<TableIndicator>().Single().CheckDetection())
                                    result = 0;
                            }
                            catch (Exception error) { Console.Error.WriteLine(error); }
                            window.Close();
                        }));
                    };
                    Application.Run(window);
                    return result;
                }
                if (mirror && args.Length == 1) window.SetSource(Path.GetFullPath(args[0]));
                Application.Run(window);
            }
            return 0;
        }
        catch (Exception error)
        {
            if (!check && !checkMirror) MessageBox.Show(error.Message, mirror ? "КВАНТ-2А · Таблица для правок" : "КВАНТ-2А · Учебный редактор");
            else Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            if ((check || checkMirror) && path != null)
                foreach (string file in new[] { path, path + ".bak", path + ".lock" })
                    if (File.Exists(file)) File.Delete(file);
        }
    }

    internal static Measurement Example(int id, DateTime timestamp, string element, double concentration)
    {
        return new Measurement(id, new Dictionary<string, object>
        {
            { "DT", timestamp }, { "Name", "Учебная проба " + id }, { "Element", element },
            { "Conc", concentration }, { "Razm", "мг/л" }, { "SKO", null },
            { "ProbaConc", null }, { "ProbaRazm", "" }
        });
    }
}

internal sealed class DemoWindow : Form
{
    private readonly string[] Fields = { "DT", "Name", "Element", "Conc", "Razm", "SKO", "ProbaConc", "ProbaRazm" };
    private readonly string[] Titles = { "Дата и время", "Название", "Элемент", "В образце", "Ед. образца", "СКО", "В пробе", "Ед. пробы" };
    private readonly DataGridView grid = new DataGridView();
    private readonly TextBox search = new TextBox { Width = 170 };
    private readonly TextBox element = new TextBox { Width = 48 };
    private readonly DateTimePicker from = MakeDateFilter();
    private readonly DateTimePicker through = MakeDateFilter();
    private readonly ToolStripStatusLabel status = new ToolStripStatusLabel();
    private readonly ToolStripStatusLabel sourceStatus = new ToolStripStatusLabel { Spring = true, TextAlign = System.Drawing.ContentAlignment.MiddleLeft };
    private readonly string path;
    private readonly bool mirror;
    private bool viewingSource;
    private readonly ToolStripButton sourceButton = new ToolStripButton("Исходные значения");
    private readonly ToolStripButton localButton = new ToolStripButton("Мои правки");
    private readonly ToolStrip actions = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
    private readonly Timer sourceTimer = new Timer { Interval = 5000 };
    private string sourcePath;
    private BdeSource database;
    private string lastSourceText;
    private bool sourcePaused;
    private DemoTableFile file;
    private int savedCount;

    public DemoWindow(string path, DemoTableFile file, bool mirror)
    {
        this.path = path;
        this.file = file;
        this.mirror = mirror;
        Text = mirror ? "КВАНТ-2А · Таблица для правок" : "ДЕМО · КВАНТ-2А · Учебная таблица";
        Width = mirror ? 980 : Math.Min(1080, Screen.PrimaryScreen.WorkingArea.Width);
        Height = 470;
        MinimumSize = new System.Drawing.Size(620, 300);
        StartPosition = FormStartPosition.CenterScreen;

        AddAction(actions, "Изменить", Edit);
        AddAction(actions, "Копировать строки", CopyRows);
        if (!mirror) AddAction(actions, "Добавить", Add);
        AddAction(actions, "Удалить", Delete);
        AddAction(actions, "Отменить", () => Change("Отмена", reason => file.Session.Undo(reason)));
        if (!mirror) AddAction(actions, "Исходные значения", () => Change("Восстановление исходных значений", reason => file.Session.RestoreOriginal(reason)));
        AddAction(actions, "Сохранить", Save);
        AddAction(actions, "Из резервной копии", Restore);
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        AddFilter(filters, "Поиск", search);
        AddFilter(filters, "Элемент", element);
        AddFilter(filters, "С даты", from);
        AddFilter(filters, "По дату", through);
        search.TextChanged += delegate { RefreshRows(); };
        element.TextChanged += delegate { RefreshRows(); };
        from.ValueChanged += delegate { RefreshRows(); };
        through.ValueChanged += delegate { RefreshRows(); };

        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.Columns.Add("ID", "ID");
        if (mirror)
        {
            Fields = Fields.Concat(new[] { "RSKO" }).ToArray();
            Titles = Titles.Concat(new[] { "ОСКО, %" }).ToArray();
        }
        for (int i = 0; i < Fields.Length; i++) grid.Columns.Add(Fields[i], Titles[i]);
        if (mirror)
        {
            grid.Columns["ID"].Visible = false;
            grid.Columns["DT"].MinimumWidth = 130;
            grid.Columns["Name"].MinimumWidth = 105;
            grid.Columns["RSKO"].DisplayIndex = grid.Columns["SKO"].DisplayIndex + 1;
        }
        else ConfigureDemoGrid();
        foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex > 0) EditField(e.ColumnIndex - 1);
        };
        var bottom = new StatusStrip { ShowItemToolTips = true };
        bottom.Items.Add(status);
        var sourceActions = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
        if (mirror)
        {
            AddAction(sourceActions, "Подключить БД", ConnectDatabase);
            AddAction(sourceActions, "Вставить из буфера", () => ImportText(Clipboard.GetText(), false));
            AddAction(sourceActions, "Загрузить файл", LoadFile);
            AddAction(sourceActions, "Следить за файлом", FollowFile);
            AddAction(sourceActions, "Остановить", () => SetSource(null));
            bottom.Items.Add(sourceStatus);
            sourceStatus.Text = "Ожидает выгрузку";
            sourceTimer.Tick += delegate { PollSource(); };
        }
        Controls.Add(grid);
        Controls.Add(bottom);
        Controls.Add(filters);
        if (mirror) Controls.Add(sourceActions);
        else sourceActions.Dispose();
        Controls.Add(actions);
        if (mirror)
        {
            var modes = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
            modes.Items.AddRange(new ToolStripItem[] { sourceButton, localButton });
            sourceButton.Click += delegate { SetView(true); };
            localButton.Click += delegate { SetView(false); };
            Controls.Add(modes);
            SetView(false);
        }
        if (!mirror) Controls.Add(new TableIndicator());
        RefreshRows();
    }

    private void SetView(bool source)
    {
        int[] selected = SelectedIds();
        int column = grid.CurrentCell == null ? 1 : grid.CurrentCell.ColumnIndex;
        viewingSource = source;
        sourceButton.Checked = source;
        localButton.Checked = !source;
        Text = source ? "КВАНТ-2А · Исходные значения · Только чтение" : "КВАНТ-2А · Локальные правки";
        foreach (ToolStripItem item in actions.Items)
            item.Enabled = !source || item.Text == "Копировать строки" || item.Text == "Сохранить";
        RefreshRows();
        if (selected.Length == 0) return;
        var matches = grid.Rows.Cast<DataGridViewRow>().Where(row => selected.Contains((int)row.Cells[0].Value)).ToArray();
        grid.ClearSelection();
        if (matches.Length == 0) return;
        grid.CurrentCell = matches[0].Cells[column];
        foreach (var row in matches) row.Selected = true;
    }

    private void ConfigureDemoGrid()
    {
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Color.FromArgb(213, 223, 231);
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(224, 234, 241);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(28, 53, 78);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(3, 6, 3, 6);
        grid.DefaultCellStyle.Padding = new Padding(3, 0, 3, 0);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(35, 83, 124);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(243, 248, 251);
        grid.RowTemplate.Height = Math.Max(28, grid.Font.Height + 10);
        int[] widths = { 44, 148, 153, 74, 140, 80, 80, 98, 80 };
        for (int i = 0; i < widths.Length; i++)
        {
            grid.Columns[i].MinimumWidth = widths[i];
            grid.Columns[i].FillWeight = widths[i];
        }
        foreach (string field in new[] { "ID", "Conc", "SKO", "ProbaConc" })
            grid.Columns[field].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
    }

    private void ConnectDatabase()
    {
        if (IsDirty) throw new InvalidOperationException("Сначала сохраните локальные изменения.");
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        using (var dialog = new OpenFileDialog {
            Title = "Выберите дежурную таблицу одной базы КВАНТ",
            InitialDirectory = Path.Combine(folder, "Database"),
            Filter = "Дежурная таблица|FreeMeasures.DB", RestoreDirectory = true })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            SetSource(null);
            Environment.CurrentDirectory = folder;
            try
            {
                try { StartDatabase(dialog.FileName, null); }
                catch (UnauthorizedAccessException)
                {
                    using (var prompt = new Form { Text = "BDE · Доступ к FreeMeasures.DB",
                        ClientSize = new Size(390, 115), StartPosition = FormStartPosition.CenterParent,
                        FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
                    {
                        var input = new TextBox { Left = 12, Top = 38, Width = 366, UseSystemPasswordChar = true };
                        var ok = new Button { Left = 165, Top = 75, Width = 110, Text = "Подключить", DialogResult = DialogResult.OK };
                        var cancel = new Button { Left = 285, Top = 75, Width = 93, Text = "Отмена", DialogResult = DialogResult.Cancel };
                        prompt.Controls.Add(new Label { Left = 12, Top = 12, AutoSize = true, Text = "Введите пароль таблицы для чтения через BDE" });
                        prompt.Controls.AddRange(new Control[] { input, ok, cancel });
                        prompt.AcceptButton = ok;
                        prompt.CancelButton = cancel;
                        if (prompt.ShowDialog(this) != DialogResult.OK || input.Text.Length == 0) return;
                        StartDatabase(dialog.FileName, input.Text);
                    }
                }
            }
            catch { SetSource(null); throw; }
        }
    }

    private void StartDatabase(string selected, string password)
    {
        database = new BdeSource(selected, password);
        sourcePath = selected;
        RefreshDatabase();
        SetView(true);
        sourceTimer.Start();
    }

    private void RefreshDatabase()
    {
        var records = database.Read();
        int changed = MirrorSource.Synchronize(file, records, MirrorSource.Fields);
        if (changed > 0) Save();
        sourceStatus.Text = String.Format("BDE · Прочитано {0} · Обновлено {1} · {2:HH:mm:ss}",
            records.Count, changed, DateTime.Now);
        sourceStatus.ToolTipText = sourcePath;
    }

    private void LoadFile()
    {
        string selected = ChooseSource();
        if (selected != null) ImportText(MirrorSource.ReadFile(selected), false);
    }

    private void FollowFile()
    {
        string selected = ChooseSource();
        if (selected != null) SetSource(selected);
    }

    private string ChooseSource()
    {
        using (var dialog = new OpenFileDialog { RestoreDirectory = true, Filter = "Текстовые выгрузки|*.tsv;*.txt;*.csv" })
            return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    internal void SetSource(string selected)
    {
        sourceTimer.Stop();
        if (database != null) database.Dispose();
        database = null;
        sourcePath = selected;
        lastSourceText = null;
        sourcePaused = false;
        if (sourcePath == null) sourceStatus.Text = "Отслеживание остановлено";
        else
        {
            PollSource();
            sourceTimer.Start();
        }
    }

    private void PollSource()
    {
        if (!Enabled) return;
        if (IsDirty)
        {
            sourcePaused = true;
            sourceStatus.Text = "Импорт продолжится после сохранения правок";
            sourceStatus.ToolTipText = sourceStatus.Text;
            return;
        }
        try
        {
            if (database != null)
            {
                RefreshDatabase();
                return;
            }
            string text = MirrorSource.ReadFile(sourcePath);
            if (text == lastSourceText)
            {
                if (sourcePaused)
                {
                    sourceStatus.Text = "Отслеживается " + Path.GetFileName(sourcePath);
                    sourceStatus.ToolTipText = sourceStatus.Text;
                }
                sourcePaused = false;
                return;
            }
            ImportText(text, true);
            lastSourceText = text;
            sourcePaused = false;
        }
        catch (Exception error)
        {
            sourceStatus.Text = error.Message;
            sourceStatus.ToolTipText = error.Message;
            lastSourceText = null;
        }
    }

    private void ImportText(string text, bool following)
    {
        bool saveAutomatically = !IsDirty;
        int count = MirrorSource.Import(file, text);
        if (count != 0)
        {
            RefreshRows();
            if (saveAutomatically) Save();
        }
        sourceStatus.Text = (following ? Path.GetFileName(sourcePath) + " · " : "") +
            (count == 0 ? "Изменений нет" : "Добавлено или обновлено строк: " + count);
        sourceStatus.ToolTipText = sourceStatus.Text;
    }

    public bool CheckVisibleRows()
    {
        return Visible && grid.Visible && grid.Rows.Count == 3 && (int)grid.Rows[0].Cells[0].Value == 2;
    }

    internal bool CheckMirror()
    {
        const string header = "ID;Дата;Время;Название;Элемент;В образце;ОСКО\r\n";
        const string first = "18;12.12.2026;08:30:01;Проба А;Cu;1,25;2,5\r\n";
        const string later = "19;12.12.2026;09:15:00;\"Проба; Б\";Fe;3,75;\r\n";
        string source = path + ".csv";
        try
        {
            File.WriteAllText(source, header + first, System.Text.Encoding.GetEncoding(1251));
            SetSource(source);
            var imported = file.Session.View().Single();
            if (grid.Rows.Count != 1 || imported.Name != "Проба А" ||
                imported.Timestamp != new DateTime(2026, 12, 12, 8, 30, 1) ||
                (double)imported.Get("Conc") != 1.25 || (double)imported.Get("RSKO") != 2.5) return false;
            file.Session.Edit(new[] { imported.Id }, "Name", "Локальная правка", "Проверка");
            Save();
            File.WriteAllText(source, header + first + later);
            PollSource();
            file = DemoTableFile.Open(path);
            savedCount = 0;
            var rows = file.Session.View();
            if (grid.Rows.Count != 2 || rows[0].Name != "Проба; Б" ||
                rows[1].Name != "Локальная правка") return false;
            string refreshed = first.Replace("Проба А", "Проба В").Replace("1,25", "7,125");
            File.WriteAllText(source, header + refreshed + later);
            PollSource();
            file = DemoTableFile.Open(path);
            savedCount = 0;
            SetView(true);
            if ((string)grid.Rows[1].Cells["Name"].Value != "Проба В" || actions.Items[0].Enabled ||
                (double)file.SourceRows[imported.Id].Get("Conc") != 7.125) return false;
            SetView(false);
            if ((string)grid.Rows[1].Cells["Name"].Value != "Локальная правка" ||
                (double)file.Session.View()[1].Get("Conc") != 7.125 ||
                !grid.Rows[1].Cells["Name"].ToolTipText.Contains("Проба В")) return false;
            if (MirrorSource.Import(file, header + refreshed.Replace("Проба В", "Проба Г") + later) != 1)
                return false;
            Save();
            file = DemoTableFile.Open(path);
            savedCount = 0;
            if (file.SourceRows[imported.Id].Name != "Проба Г" || file.Session.View()[1].Name != "Локальная правка")
                return false;
            file.Session.Delete(new[] { imported.Id }, "Проверка удаления");
            Save();
            file = DemoTableFile.Open(path);
            savedCount = 0;
            if (MirrorSource.Import(file, header + refreshed.Replace("Проба В", "Проба Г") + later) != 0 ||
                file.Session.View().Count != 1 || file.SourceRows.Count != 2)
                return false;
            string anonymous = "DT\tName\tElement\tConc\r\n2026-12-12 08:30\tПроба В\tFe\t2.5\r\n";
            if (MirrorSource.Import(file, anonymous) != 1 || MirrorSource.Import(file, anonymous) != 0)
                return false;
            Save();
            try { MirrorSource.Import(file, header + first + later.Replace("3,75", "ошибка")); }
            catch (FormatException) { return file.Session.View().Count == 2; }
            return false;
        }
        finally
        {
            SetSource(null);
            if (File.Exists(source)) File.Delete(source);
        }
    }

    internal bool CheckDemoEdit()
    {
        file.Session.Edit(new[] { 2 }, "Name", "Проверка демо", "Проверка подсветки");
        Save();
        var cell = grid.Rows[0].Cells["Name"];
        return cell.Style.BackColor == Color.PaleGoldenrod &&
            cell.ToolTipText.Contains("Учебная проба 2") &&
            DemoTableFile.Open(path).Session.View().First().Name == "Проверка демо";
    }

    public bool CheckCopySelection()
    {
        grid.ClearSelection();
        if (grid.GetClipboardContent() != null) return false;
        grid.Rows[2].Selected = true;
        grid.Rows[0].Selected = true;
        var data = grid.GetClipboardContent();
        if (data == null || !data.GetDataPresent(DataFormats.Html)) return false;
        var lines = ((string)data.GetData(DataFormats.UnicodeText))
            .Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        return lines.Length == 3 && lines[0].StartsWith("ID\t", StringComparison.Ordinal) &&
            lines[1].StartsWith("2\t", StringComparison.Ordinal) &&
            lines[2].StartsWith("1\t", StringComparison.Ordinal) && lines[2].Contains("Учебная проба 1");
    }

    private void CopyRows()
    {
        var data = grid.GetClipboardContent();
        if (data == null) return;
        Clipboard.SetDataObject(data, true);
        status.Text = "Скопировано строк: " + grid.SelectedRows.Count;
    }

    private static DateTimePicker MakeDateFilter()
    {
        return new DateTimePicker { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, Width = 118 };
    }

    private static void AddFilter(FlowLayoutPanel filters, string title, Control control)
    {
        filters.Controls.Add(new Label { Text = title, AutoSize = true, Margin = new Padding(8, 6, 2, 0) });
        filters.Controls.Add(control);
    }

    private void AddAction(ToolStrip strip, string title, Action run)
    {
        strip.Items.Add(title, null, delegate { Run(run); });
    }

    private void Run(Action run)
    {
        try { run(); }
        catch (Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void RefreshRows()
    {
        grid.Rows.Clear();
        DateTime? start = from.Checked ? (DateTime?)from.Value.Date : null;
        DateTime? end = through.Checked ? (DateTime?)through.Value.Date : null;
        if (start > end)
        {
            status.Text = "Начальная дата позже конечной.";
            return;
        }
        var session = viewingSource ? new EditorSession(file.SourceRows.Values) : file.Session;
        var rows = session.View(search.Text, element.Text, start, end);
        var changes = mirror ? null : file.Session.PendingChanges().ToDictionary(change => change.Id);
        foreach (var row in rows)
        {
            var cells = new List<object> { row.Id };
            cells.AddRange(Fields.Select(field => (object)FormatValue(row.Get(field))));
            int index = grid.Rows.Add(cells.ToArray());
            if (viewingSource) continue;
            Measurement baseline;
            if (mirror)
            {
                if (!file.SourceRows.TryGetValue(row.Id, out baseline)) continue;
            }
            else
            {
                RowChange change;
                if (!changes.TryGetValue(row.Id, out change)) continue;
                baseline = change.Before;
            }
            foreach (string field in Fields)
            {
                if (baseline != null && Equals(baseline.Get(field), row.Get(field))) continue;
                var cell = grid.Rows[index].Cells[field];
                cell.Style.BackColor = Color.PaleGoldenrod;
                cell.Style.SelectionBackColor = Color.FromArgb(132, 87, 12);
                cell.ToolTipText = baseline == null ? "Новая учебная строка" :
                    (mirror ? "В источнике: " : "При открытии: ") + FormatValue(baseline.Get(field));
            }
        }
        status.Text = mirror ? String.Format("{0} · Строк: {1} · {2}", viewingSource ? "Источник" : "Локальная копия",
            rows.Count, IsDirty ? "Не сохранено" : "Сохранено") :
            String.Format("Учебные данные · Показано {0} · Изменено с открытия {1} · {2}",
            rows.Count, changes.Count, IsDirty ? "Есть несохранённые действия" : "Сохранено");
    }

    private bool IsDirty { get { return file.SourceChanged || file.Session.Audit.Count != savedCount; } }

    private int[] SelectedIds()
    {
        return grid.SelectedRows.Cast<DataGridViewRow>().Select(row => (int)row.Cells[0].Value).ToArray();
    }

    private void Edit()
    {
        if (grid.CurrentCell != null) EditField(Math.Max(0, grid.CurrentCell.ColumnIndex - 1));
    }

    private void EditField(int fieldIndex)
    {
        if (viewingSource) return;
        int[] ids = SelectedIds();
        if (ids.Length == 0) return;
        var row = file.Session.View().First(item => item.Id == ids[0]);
        using (var prompt = new EditPrompt(Titles[fieldIndex], ids.Length == 1 ? FormatValue(row.Get(Fields[fieldIndex])) : ""))
        {
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            Run(() =>
            {
                file.Session.Edit(ids, Fields[fieldIndex], ParseValue(Fields[fieldIndex], prompt.Value), prompt.Reason);
                RefreshRows();
            });
        }
    }

    private void Change(string title, Action<string> change)
    {
        using (var prompt = new EditPrompt(title, null))
        {
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            change(prompt.Reason);
            RefreshRows();
        }
    }

    private void Add()
    {
        Change("Добавление учебной строки", reason =>
        {
            int next = file.Session.View().Select(row => row.Id).Concat(
                file.Session.PendingChanges().Select(change => change.Id)).DefaultIfEmpty().Max() + 1;
            file.Session.Add(Program.Example(next, DateTime.Now, "", 0).WithValue("Conc", null), reason);
        });
    }

    private void Delete()
    {
        int[] ids = SelectedIds();
        if (ids.Length != 0 && MessageBox.Show(this, "Удалить выбранные записи (" + ids.Length + ")?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            Change("Удаление", reason => file.Session.Delete(ids, reason));
    }

    private void Save()
    {
        file.Save();
        savedCount = file.Session.Audit.Count;
        RefreshRows();
    }

    private void Restore()
    {
        if (IsDirty && MessageBox.Show(this, "Несохранённые действия будут потеряны. Продолжить?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Change("Восстановление из резервной копии", reason =>
        {
            file = DemoTableFile.RestorePrevious(path, reason);
            savedCount = 0;
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (IsDirty)
        {
            var answer = MessageBox.Show(this, "Сохранить изменения перед выходом?", Text,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (answer == DialogResult.Yes) Run(Save);
            e.Cancel = answer == DialogResult.Cancel || (answer == DialogResult.Yes && IsDirty);
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            sourceTimer.Dispose();
            if (database != null) database.Dispose();
        }
        base.Dispose(disposing);
    }

    private static string FormatValue(object value)
    {
        if (value is DateTime) return ((DateTime)value).ToString("dd.MM.yyyy HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
        if (value is double) return ((double)value).ToString("R", CultureInfo.CurrentCulture);
        return Convert.ToString(value, CultureInfo.CurrentCulture);
    }

    private static object ParseValue(string field, string input)
    {
        if (field == "DT")
        {
            if (String.IsNullOrWhiteSpace(input)) return null;
            return DateTime.ParseExact(input.Trim(), new[] { "dd.MM.yyyy HH:mm:ss.FFFFFFF", "dd.MM.yyyy HH:mm", "dd.MM.yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None);
        }
        if (field == "RSKO") return MirrorSource.ParseNumber(input);
        if (field == "Conc" || field == "SKO" || field == "ProbaConc")
        {
            if (String.IsNullOrWhiteSpace(input)) return null;
            double number;
            if ((!Double.TryParse(input, NumberStyles.Float, CultureInfo.CurrentCulture, out number) &&
                 !Double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) ||
                Double.IsNaN(number) || Double.IsInfinity(number))
                throw new FormatException("Введите конечное число или оставьте поле пустым.");
            return number;
        }
        return input;
    }
}
