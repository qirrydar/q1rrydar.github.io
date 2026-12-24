using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

[assembly: System.Reflection.AssemblyVersion("0.24.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.24.0.0")]

internal static class Program
{
    internal static void ValidateWorkspace(string path)
    {
        LaunchSafety.LocalFile(path, true);
        LaunchSafety.LocalFile(path + ".bak", true);
        LaunchSafety.LocalFile(path + ".lock", true);
    }

    internal static DemoTableFile OpenTable(string path, bool mirror)
    {
        if (mirror) ValidateWorkspace(path);
        return File.Exists(path) || File.Exists(path + ".bak") ?
            DemoTableFile.OpenOrRecover(path, damaged => MessageBox.Show(
                (damaged == null ? "Таблица не найдена." : "Таблица повреждена. Сохраним повреждённый файл отдельно.\n" + damaged) +
                "\n\nВосстановить предыдущую версию из файла\n" + path + ".bak?\nПоследних изменений в ней может не быть.",
                "Восстановление таблицы", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes) :
            DemoTableFile.Create(path, mirror ? new Measurement[0] : new[] {
                Example(1, new DateTime(2026, 12, 9, 8, 30, 0), "Cu", 1.2345678901234567),
                Example(2, new DateTime(2026, 12, 10, 14, 15, 0), "Fe", 2.5),
                Example(3, new DateTime(2026, 12, 10, 9, 10, 0), "Cu", 0.125)
            });
    }

    internal static string StartupFile(string[] args)
    {
        if (args.Length != 1 || String.IsNullOrEmpty(args[0]) || args[0].StartsWith("-"))
            throw new ArgumentException("Неверные параметры запуска. Проверьте ярлык КВАНТ.");
        string file = args[0];
        string extension = Path.GetExtension(file).ToLowerInvariant();
        if (extension == ".kvantdemo") LaunchSafety.LocalFile(file, true);
        else
        {
            if (!new[] { ".xlsx", ".csv", ".txt", ".tsv", ".db" }.Contains(extension))
                throw new ArgumentException("Неподдерживаемый тип файла для запуска.");
            LaunchSafety.LocalFile(file);
        }
        return file;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        bool check = args.Length == 1 && args[0] == "--check-ui";
        bool checkMirror = args.Length == 1 && args[0] == "--check-mirror";
#if MIRROR
        bool mirror = !check;
#else
        bool mirror = checkMirror;
#endif
        bool trial = mirror && args.Length == 1 && args[0] == "--trial";
        bool together = mirror && args.Length == 2 && (args[0] == "--together" || args[0] == "--observe");
        string instance = trial ? "KvantMirror.Trial" : "KvantMirror.Main";
        System.Threading.Mutex gate = null;
        string path = null;
        try
        {
            LaunchSafety.Initialize();
            string selected = mirror && args.Length != 0 && !trial && !together && !checkMirror ? StartupFile(args) : null;
            bool openCopy = selected != null && String.Equals(Path.GetExtension(selected), ".kvantdemo", StringComparison.OrdinalIgnoreCase);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (together)
            {
                KvantLaunch.WatchJournal(args[1],args[0] == "--together",Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KvantMirror","Table.kvantdemo"));
                return 0;
            }
            if (mirror && (args.Length == 0 || trial))
            {
                bool first;
                gate = new System.Threading.Mutex(false, @"Local\" + instance, out first);
                if (!first)
                {
                    KvantLaunch.RestoreMirror(instance);
                    return 0;
                }
            }
            if (check || checkMirror)
                path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".kvantdemo");
            else if (openCopy)
            {
                path = selected;
                if (!File.Exists(path) && !File.Exists(path + ".bak")) throw new FileNotFoundException("Копия зеркала не найдена.");
            }
            else if (mirror)
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KvantMirror");
                if (trial) folder = Path.Combine(folder, "Trial");
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, "Table.kvantdemo");
            }
            else path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Учебная таблица.kvantdemo");

            DemoTableFile table = OpenTable(path,mirror);
            if (table == null) return 0;
            using (var window = new DemoWindow(path, table, mirror, trial ? "ПРОВЕРКА" : openCopy ? Path.GetFileName(path) : ""))
            {
                if (check || checkMirror)
                {
                    window.RunningCheck = true;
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
                if (gate != null) window.Shown += delegate { window.ResumeWatch(); };
                if (gate != null) window.Shown += delegate { KvantLaunch.SetProp(window.Handle, instance, new IntPtr(1)); };
                if (selected != null && !openCopy) window.Shown += delegate { window.OpenExport(selected); };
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
            if (gate != null) gate.Dispose();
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

internal sealed partial class DemoWindow : Form
{
    private readonly string[] Fields = { "DT", "Name", "Element", "Conc", "Razm", "SKO", "ProbaConc", "ProbaRazm" };
    private readonly string[] Titles = { "Дата и время", "Название", "Элемент", "В образце", "Ед. образца", "СКО", "В пробе", "Ед. пробы" };
    private readonly DataGridView grid = new MeasurementGrid();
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
    private readonly Timer filterTimer = new Timer { Interval = 300 };
    private DateTime lastFileCheck, lastWrite;
    private long lastLength = -1;
    private string sourcePath;
    private BdeSource database;
    private byte[] lastSourceBytes;
    private ExportMap sourceMap;
    private bool sourcePaused;
    private DemoTableFile file;
    private int savedCount;

    internal bool RunningCheck;
    private readonly string workspace;
    private byte[] pendingBytes;
    private readonly ToolStripButton differences = new ToolStripButton("Только отличия") { CheckOnClick = true };
    private bool oldestFirst;

    public DemoWindow(string path, DemoTableFile file, bool mirror, string workspaceName = "")
    {
        workspace = workspaceName;
        this.path = path;
        this.file = file;
        this.mirror = mirror;
        Text = mirror ? "КВАНТ-2А · Таблица для правок" : "ДЕМО · КВАНТ-2А · Учебная таблица";
        Width = Math.Min(mirror ? 910 : 1080, Screen.PrimaryScreen.WorkingArea.Width);
        Height = Math.Min(mirror ? 836 : 470, Screen.PrimaryScreen.WorkingArea.Height);
        MinimumSize = new System.Drawing.Size(620, mirror ? 510 : 300);
        StartPosition = FormStartPosition.CenterScreen;

        AddAction(actions, "Изменить", Edit);
        AddAction(actions, "Копировать строки", CopyRows);
        if (mirror) AddAction(actions, "Добавить локально", AddLocal);
        else AddAction(actions, "Добавить", Add);
        AddAction(actions, "Удалить", Delete);
        AddAction(actions, "Отменить", () => Change("Отмена", reason => file.Session.Undo(reason)));
        if (!mirror) AddAction(actions, "Исходные значения", () => Change("Восстановление исходных значений", reason => file.Session.RestoreOriginal(reason)));
        AddAction(actions, "Сохранить", Save);
        if (mirror)
        {
            var copies = new ToolStripDropDownButton("Копии");
            copies.DropDownItems.Add("Создать пустую таблицу…", null, delegate { Run(NewWorkspace); });
            copies.DropDownItems.Add("Сохранить отдельную копию…", null, delegate { Run(SaveSeparate); });
            copies.DropDownItems.Add("Открыть копию в новом окне…", null, delegate { Run(OpenSeparate); });
            copies.DropDownItems.Add("Восстановить предыдущую версию…", null, delegate { Run(Restore); });
            actions.Items.Add(copies);
            AddAction(actions, "Журнал", ShowHistory);
        }
        else AddAction(actions, "Из резервной копии", Restore);
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        AddFilter(filters, "Поиск", search);
        AddFilter(filters, "Элемент", element);
        AddFilter(filters, "С даты", from);
        AddFilter(filters, "По дату", through);
        filterTimer.Tick += delegate { filterTimer.Stop(); RefreshRows(); };
        search.TextChanged += delegate { filterTimer.Stop(); filterTimer.Start(); };
        element.TextChanged += delegate { filterTimer.Stop(); filterTimer.Start(); };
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
            Fields = new[] { "DT", "Time", "Name", "Element", "Conc", "Razm", "SKO", "RSKO", "ProbaConc", "ProbaRazm", "Method", "Procedure", "Calibration" };
            Titles = new[] { "Дата", "Время", "Название", "Элемент", "С в образце", "Размерность", "СКО", "ОСКО, %", "С в пробе", "Размерность", "Метод", "Методика", "Калибровка" };
        }
        for (int i = 0; i < Fields.Length; i++) grid.Columns.Add(Fields[i], Titles[i]);
        if (mirror)
        {
            grid.Columns["ID"].Visible = false;
            grid.Columns.Add("Origin", "ID источника");
            grid.Columns.Add("State", "Состояние");
            grid.Columns["Origin"].Visible = grid.Columns["State"].Visible = false;
            grid.Columns["Origin"].ReadOnly = grid.Columns["State"].ReadOnly = true;
            ConfigureJournalGrid();
        }
        else ConfigureDemoGrid();
        foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        if (mirror) grid.Columns["DT"].SortMode = DataGridViewColumnSortMode.Programmatic;
        if (!mirror) grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex > 0 && e.ColumnIndex <= Fields.Length) Run(() => EditField(e.ColumnIndex - 1));
        };
        var bottom = new StatusStrip { ShowItemToolTips = true };
        bottom.Items.Add(status);
        var sourceActions = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
        if (mirror)
        {
            AddClientButton(sourceActions);
            var fetch = new ToolStripSplitButton("Получить всё из КВАНТ") {
                ToolTipText = "Снять фильтры, прочитать параллельные определения и получить итоги через Excel"
            };
            fetch.ButtonClick += delegate { Run(() => FetchKvant(true)); };
            fetch.DropDownItems.Add("Только текущая выборка", null, delegate { Run(() => FetchKvant(false)); });
            sourceActions.Items.Add(fetch);
            AddAction(sourceActions, "Лист Excel", () =>
            {
                if (IsDirty) throw new InvalidOperationException("Сначала сохраните локальные изменения.");
                PreviewExport(ExcelSelection.Active(true), "Активный лист Excel", null, null);
            });
            AddAction(sourceActions, "Загрузить файл", () => ChooseSource(false));
            var more = new ToolStripDropDownButton("Ещё");
            more.DropDownItems.Add("Вставить из буфера", null, delegate { Run(() => OpenExport(null, false)); });
            more.DropDownItems.Add("Диапазон Excel", null, delegate { Run(() =>
            {
                if (IsDirty) throw new InvalidOperationException("Сначала сохраните локальные изменения.");
                PreviewExport(ExcelSelection.Active(), "Выделение Excel", null, null);
            }); });
            more.DropDownItems.Add("Подключить БД", null, delegate { Run(ConnectDatabase); });
            more.DropDownItems.Add("Следить за файлом", null, delegate { Run(() => ChooseSource(true)); });
            sourceActions.Items.Add(more);
            AddAction(sourceActions, "Остановить", () => StopWatch());
            bottom.Items.Add(sourceStatus);
            sourceStatus.Text = "Импорт и ярлык — в меню «Вид»";
            sourceTimer.Tick += delegate { PollSourceIfChanged(); };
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
            modes.Items.Add(new ToolStripSeparator());
            modes.Items.Add(differences);
            differences.CheckedChanged += delegate { RefreshRows(); };
            AddAction(modes, "Вернуть из источника", RevertSelection);
            AddAction(modes, "Сбросить фильтры", ResetFilters);
            Controls.Add(modes);
            BuildJournal(modes, filters, sourceActions, bottom);
            SetView(false);
        }
        if (!mirror) { Controls.Add(new TableIndicator()); RefreshRows(); }
    }

    private void UpdateJournalTitle()
    {
        Text = !showBottom.Checked ? "Дежурная таблица" :
            "Дежурная таблица · Зеркало" + (workspace.Length == 0 ? "" : " · " + workspace) +
            (viewingSource ? " · Исходные значения · Только чтение" : "");
    }

    private void SetView(bool source)
    {
        if (!EndJournalEdit()) return;
        var selected = new HashSet<int>(SelectedIds());
        int column = grid.CurrentCell == null ? FirstJournalColumn : grid.CurrentCell.ColumnIndex;
        viewingSource = source;
        sourceButton.Checked = source;
        localButton.Checked = !source;
        grid.ReadOnly = source;
        grid.Columns["Origin"].ReadOnly = grid.Columns["State"].ReadOnly = true;
        UpdateJournalTitle();
        foreach (ToolStripItem item in actions.Items)
            item.Enabled = !source || item.Text == "Копировать строки" || item.Text == "Сохранить" || item.Text == "Журнал" || item.Text == "Копии";
        RefreshRows();
        if (selected.Count == 0) return;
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
            OpenExport(dialog.FileName, true);
        }
    }

    private string AskPassword()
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
            return prompt.ShowDialog(this) == DialogResult.OK ? input.Text : null;
        }
    }

    internal void ImportDatabase(string selected, bool follow, Func<string> requestPassword)
    {
        if (IsDirty) throw new InvalidOperationException("Сначала сохраните локальные изменения.");
        string fullPath = Path.GetFullPath(selected);
        string previous = Environment.CurrentDirectory;
        SetSource(null);
        try
        {
            Environment.CurrentDirectory = AppDomain.CurrentDomain.BaseDirectory;
            try { StartDatabase(fullPath, null); }
            catch (UnauthorizedAccessException)
            {
                if (database == null) throw;
                SetSource(null);
                string password = requestPassword();
                if (String.IsNullOrEmpty(password)) return;
                StartDatabase(fullPath, password);
            }
            SetView(true);
            if (follow) sourceTimer.Start();
            else
            {
                string result = sourceStatus.Text;
                SetSource(null);
                sourceStatus.Text = result + " · Разовый импорт";
                sourceStatus.ToolTipText = fullPath;
            }
        }
        catch { SetSource(null); throw; }
        finally { Environment.CurrentDirectory = previous; }
    }

    private void StartDatabase(string selected, string password)
    {
        database = new BdeSource(selected, password);
        sourcePath = selected;
        RefreshDatabase();
    }

    private void RefreshDatabase()
    {
        var records = database.Read();
        int changed = CommitImport(records, MirrorSource.Fields);
        sourceStatus.Text = String.Format("BDE · Прочитано {0} · Обновлено {1} · {2:HH:mm:ss}",
            records.Count, changed, DateTime.Now);
        sourceStatus.ToolTipText = sourcePath;
    }

    private void ChooseSource(bool follow)
    {
        using (var dialog = new OpenFileDialog { RestoreDirectory = true,
            Filter = "Таблицы КВАНТ|FreeMeasures.DB;*.xlsx;*.tsv;*.txt;*.csv|База КВАНТ|FreeMeasures.DB|Книги Excel|*.xlsx|Текстовые выгрузки|*.tsv;*.txt;*.csv" })
            if (dialog.ShowDialog(this) == DialogResult.OK) OpenExport(dialog.FileName, follow);
    }

    internal void OpenExport(string path)
    {
        Run(() => OpenExport(path, true));
    }

    private void OpenExport(string selected, bool follow)
    {
        if (IsDirty) throw new InvalidOperationException("Сначала сохраните локальные изменения.");
        if (selected != null && String.Equals(Path.GetExtension(selected), ".db", StringComparison.OrdinalIgnoreCase))
        {
            ChooseDatabaseReader(selected, follow);
            return;
        }
        byte[] bytes = selected == null ? null : ExportTable.Snapshot(selected);
        var table = selected == null ? ExportTable.FromText(Clipboard.GetText()) :
            ExportTable.Open(selected, bytes, null, names => ImportPreview.ChooseSheet(this, names));
        if (table == null) return;
        string title = selected == null ? "Буфер обмена" : Path.GetFileName(selected);
        PreviewExport(table, title, follow ? selected : null, bytes);
    }

    private void PreviewExport(ExportTable table, string title, string watch, byte[] bytes, uint? databaseCount = null)
    {
        using (var preview = new ImportPreview(table, title, watch != null, file))
        {
            preview.DatabaseCount = databaseCount;
            if (preview.ShowDialog(this) != DialogResult.OK) return;
            if ((databaseCount.HasValue || file.SourceRows.Count != 0) && MessageBox.Show(this, preview.Comparison(file) +
                "\n\nЗагрузить в текущую таблицу?", "Сверка с источником", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            AcceptExport(preview, title, watch, bytes);
        }
    }

    private void AcceptExport(ImportPreview preview, string title, string watch, byte[] bytes)
    {
        SetSource(null);
        ApplyExport(preview.Records, preview.Supplied, title, preview.Match);
        SetView(true);
        if (watch == null) return;
        sourcePath = watch;
        sourceMap = preview.Map;
        lastSourceBytes = bytes;
        sourceTimer.Start();
    }

    private bool watchRemembered;
    private string WatchFile { get { return path + ".watch"; } }

    private void RememberWatch()
    {
        if (database != null || sourceMap == null || sourcePath == null)
            throw new InvalidOperationException("Сначала выберите «Следить за файлом» и подтвердите импорт.");
        if (!RunningCheck && !String.Equals(path, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KvantMirror", workspace == "ПРОВЕРКА" ? "Trial" : "", "Table.kvantdemo"), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Автозагрузка доступна в основной и проверочной таблицах.");
        LaunchSafety.LocalFile(sourcePath);
        LaunchSafety.LocalFile(WatchFile, true);
        if (!RunningCheck && MessageBox.Show(this, "После запуска автоматически загружать изменения из файла?\n" +
            sourcePath + "\nИспользуйте один файл для одного прибора. Обновления будут сохраняться в зеркале.",
            "Наблюдение за выгрузкой", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        using (var buffer = new MemoryStream())
        using (var writer = new BinaryWriter(buffer))
        {
            writer.Write("KMwatch1");
            writer.Write(sourcePath);
            sourceMap.WriteLayout(writer);
            writer.Flush();
            File.WriteAllBytes(WatchFile,buffer.ToArray());
        }
        watchRemembered = true;
        sourceStatus.Text = "Автозагрузка · " + Path.GetFileName(sourcePath);
    }

    private void StopWatch()
    {
        SetSource(null);
    }

    internal void ResumeWatch()
    {
        if (!File.Exists(WatchFile)) return;
        try
        {
            if (file.SourceRows.Count == 0) throw new InvalidDataException("Сначала подтвердите первую выгрузку.");
            using (var reader = new BinaryReader(File.Open(LaunchSafety.LocalFile(WatchFile), FileMode.Open, FileAccess.Read, FileShare.Read)))
            {
                if (reader.BaseStream.Length > 65536)
                    throw new InvalidDataException("Слишком большой файл настройки наблюдения.");
                if (reader.ReadString() != "KMwatch1") throw new InvalidDataException("Повреждена настройка наблюдения.");
                string selected = reader.ReadString();
                if (!Path.IsPathRooted(selected) || !new[] {".xlsx",".csv",".tsv",".txt"}.Contains(Path.GetExtension(selected).ToLowerInvariant()))
                    throw new InvalidDataException("Неверный формат выгрузки.");
                LaunchSafety.LocalFile(selected, true);
                var layout = new ExportMap(reader);
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new InvalidDataException("Повреждена настройка наблюдения.");
                watchRemembered = true;
                sourceMap = layout;
                sourcePath = selected;
            }
            sourceStatus.Text = "Автозагрузка · " + Path.GetFileName(sourcePath);
            sourceTimer.Start();
        }
        catch (Exception ex) { sourceStatus.Text = "Автозагрузка остановлена · " + ex.Message; }
    }

    internal void SetSource(string selected)
    {
        sourceTimer.Stop();
        if (watchRemembered) { File.Delete(WatchFile); watchRemembered = false; }
        lastLength = -1;
        lastFileCheck = DateTime.MinValue;
        if (database != null) database.Dispose();
        database = null;
        sourcePath = selected;
        lastSourceBytes = null;
        pendingBytes = null;
        sourceMap = null;
        sourcePaused = false;
        if (sourcePath == null) sourceStatus.Text = "Отслеживание остановлено";
        else
        {
            PollSource();
            sourceTimer.Start();
        }
    }

    private void PollSourceIfChanged()
    {
        if (!Enabled || EditingJournal) return;
        if (database != null || sourcePath == null) { PollSource(); return; }
        try
        {
            if (watchRemembered)
            {
                try { LaunchSafety.LocalFile(sourcePath, true); }
                catch (Exception ex)
                {
                    sourceTimer.Stop();
                    sourceStatus.Text = "Автозагрузка остановлена · " + ex.Message;
                    return;
                }
            }
            var info = new FileInfo(sourcePath);
            var now = DateTime.UtcNow;
            // Recheck the contents periodically even if the filesystem timestamp did not change.
            if (info.Exists && info.Length == lastLength && info.LastWriteTimeUtc == lastWrite &&
                now - lastFileCheck < TimeSpan.FromSeconds(60) && pendingBytes == null &&
                !sourcePaused && !sourceStatus.Text.StartsWith("Ошибка импорта")) return;
            lastLength = info.Exists ? info.Length : -1;
            lastWrite = info.LastWriteTimeUtc;
            lastFileCheck = now;
        }
        catch (IOException) { /* PollSource reports the file error. */ }
        catch (UnauthorizedAccessException) { /* PollSource reports the file error. */ }
        PollSource();
    }

    private void PollSource()
    {
        if (!Enabled) return;
        if (IsDirty)
        {
            pendingBytes = null;
            sourcePaused = true;
            sourceStatus.Text = "Импорт продолжится после сохранения правок";
            sourceStatus.ToolTipText = sourceStatus.Text;
            return;
        }
        byte[] bytesForRetry = null;
        try
        {
            if (database != null)
            {
                RefreshDatabase();
                return;
            }
            byte[] bytes = ExportTable.Snapshot(sourcePath);
            if (lastSourceBytes != null && bytes.SequenceEqual(lastSourceBytes))
            {
                if (sourcePaused || pendingBytes != null || sourceStatus.Text.StartsWith("Ошибка импорта"))
                {
                    sourceStatus.Text = "Отслеживается " + Path.GetFileName(sourcePath);
                    sourceStatus.ToolTipText = sourceStatus.Text;
                }
                sourcePaused = false;
                pendingBytes = null;
                return;
            }
            // A writer may close and reopen the same file while producing a report.
            if (sourceMap != null && (pendingBytes == null || !bytes.SequenceEqual(pendingBytes)))
            {
                pendingBytes = bytes;
                sourceStatus.Text = "Выгрузка изменилась. Проверяю завершение записи…";
                return;
            }
            pendingBytes = null;
            bytesForRetry = bytes;
            var table = ExportTable.Open(sourcePath, bytes, sourceMap == null ? null : sourceMap.Sheet, null);
            var map = sourceMap ?? new ExportMap(table, table.GuessHeader());
            string[] supplied;
            var rows = map.Parse(table, out supplied);
            ApplyExport(rows, supplied, Path.GetFileName(sourcePath));
            sourceMap = map;
            lastSourceBytes = bytes;
            sourcePaused = false;
        }
        catch (Exception error)
        {
            sourceStatus.ToolTipText = error.Message;
            pendingBytes = bytesForRetry;
            sourceStatus.Text = "Ошибка импорта · " + error.Message;
        }
    }

    private int CommitImport(IList<Measurement> records, string[] supplied, ImportMatch match = null)
    {
        if (IsDirty) throw new InvalidOperationException("Сначала сохраните локальные изменения.");
        int count = MirrorSource.Synchronize(file, records, supplied, match);
        if (count == 0) return 0;
        try { file.Save(); }
        catch
        {
            file = file.LastSaved();
            savedCount = 0;
            RefreshRows();
            throw;
        }
        savedCount = file.Session.Audit.Count;
        RefreshRows();
        return count;
    }

    private void ApplyExport(IList<Measurement> records, string[] supplied, string title, ImportMatch match = null)
    {
        int count = CommitImport(records, supplied, match);
        sourceStatus.Text = title + " · Прочитано " + records.Count + " · Добавлено или обновлено " + count;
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
            PollSource();
            file = DemoTableFile.Open(path);
            savedCount = 0;
            var rows = file.Session.View();
            if (grid.Rows.Count != 2 || rows[0].Name != "Проба; Б" ||
                rows[1].Name != "Локальная правка") return false;
            string refreshed = first.Replace("Проба А", "Проба В").Replace("1,25", "7,125");
            File.WriteAllText(source, header + refreshed + later);
            PollSource();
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
            catch (FormatException)
            {
                if (file.Session.View().Count != 2) return false;
#if CHECK
                CheckExcel();
                CheckWorkflow();
#endif
                return true;
            }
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
        try { if (EndJournalEdit()) run(); }
        catch (Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void RefreshRows()
    {
        filterTimer.Stop();
        if (EditingJournal) { filterTimer.Start(); return; }
        refreshing = true;
        try { FillRows(); }
        finally { refreshing = false; if (mirror) LoadDetails(); }
    }

    private void FillRows()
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
        IEnumerable<Measurement> rows = session.View(search.Text, element.Text, start, end);
        Dictionary<int, Measurement> local = null;
        var changed = new HashSet<int>();
        if (mirror)
        {
            local = file.Session.View().ToDictionary(r => r.Id);
            foreach (var original in file.SourceRows.Values)
            {
                Measurement current;
                if (!local.TryGetValue(original.Id, out current) || !original.HasSameValues(current))
                    changed.Add(original.Id);
            }
            changed.UnionWith(local.Keys.Where(id => !file.SourceRows.ContainsKey(id)));
            if (differences.Checked) rows = rows.Where(r => changed.Contains(r.Id));
            if (oldestFirst) rows = rows.OrderBy(r => r.Timestamp == null).ThenBy(r => r.Timestamp).ThenBy(r => r.Id);
            grid.Columns["DT"].HeaderCell.SortGlyphDirection = oldestFirst ? SortOrder.Ascending : SortOrder.Descending;
        }
        var changes = mirror ? null : file.Session.PendingChanges().ToDictionary(change => change.Id);
        foreach (var row in rows)
        {
            var cells = new List<object> { row.Id };
            cells.AddRange(Fields.Select(field => (object)DisplayValue(row, field)));
            if (mirror)
            {
                cells.Add(ExternalId(row));
                cells.Add(!local.ContainsKey(row.Id) ? "Удалено локально" :
                    !file.SourceRows.ContainsKey(row.Id) ? "Локальная строка" :
                    changed.Contains(row.Id) ? (viewingSource ? "Есть правки" : "Изменено") : "Источник");
            }
            int index = grid.Rows.Add(cells.ToArray());
            grid.Rows[index].Tag = row;
            if (mirror && changed.Contains(row.Id))
                grid.Rows[index].Cells["State"].Style.BackColor = Color.PaleGoldenrod;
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
                if (baseline != null && Equals(FieldValue(baseline, field), FieldValue(row, field))) continue;
                var cell = grid.Rows[index].Cells[field];
                cell.Style.BackColor = Color.PaleGoldenrod;
                if (!mirror) cell.Style.SelectionBackColor = Color.FromArgb(132, 87, 12);
                cell.ToolTipText = baseline == null ? "Новая учебная строка" :
                    (mirror ? "В источнике: " : "При открытии: ") + DisplayValue(baseline, field);
            }
        }
        status.Text = mirror ? String.Format("{0} · Строк: {1} · Отличий: {2} · {3}", viewingSource ? "Источник" : "Мои правки",
            grid.Rows.Count, changed.Count, IsDirty ? "Не сохранено" : "Сохранено") :
            String.Format("Учебные данные · Показано {0} · Изменено с открытия {1} · {2}",
            grid.Rows.Count, changes.Count, IsDirty ? "Есть несохранённые действия" : "Сохранено");
    }

    private bool IsDirty { get { return file.SourceChanged || file.Session.Audit.Count != savedCount; } }
    private bool closeForClientExit;

    internal void CloseForClientExit()
    {
        closeForClientExit = true;
        Close();
    }

    private int[] SelectedIds()
    {
        return grid.SelectedRows.Cast<DataGridViewRow>().Select(row => (int)row.Cells[0].Value).ToArray();
    }

    private void Edit()
    {
        if (grid.CurrentCell == null) return;
        if (grid.CurrentCell.ColumnIndex > Fields.Length) throw new InvalidOperationException("Выберите ячейку с данными измерения.");
        EditField(Math.Max(0, grid.CurrentCell.ColumnIndex - 1));
    }

    private void EditField(int fieldIndex)
    {
        if (viewingSource) return;
        int[] ids = SelectedIds();
        if (ids.Length == 0) return;
        var row = file.Session.View().First(item => item.Id == ids[0]);
        string title = Titles[fieldIndex];
        if (mirror && Fields[fieldIndex] == "Razm") title = "Размерность образца";
        if (mirror && Fields[fieldIndex] == "ProbaRazm") title = "Размерность пробы";
        using (var prompt = new EditPrompt(title + (ids.Length > 1 ? " · Изменить строк — " + ids.Length : ""), ids.Length == 1 ? DisplayValue(row, Fields[fieldIndex]) : ""))
        {
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            Run(() =>
            {
                if (mirror) file.Session.Transform(ids, r => EditCell(r, Fields[fieldIndex], prompt.Value), prompt.Reason);
                else file.Session.Edit(ids, Fields[fieldIndex], ParseValue(Fields[fieldIndex], prompt.Value), prompt.Reason);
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
        if (mirror) SetView(viewingSource);
        else RefreshRows();
    }

    private void Restore()
    {
        if (!File.Exists(path + ".bak")) throw new IOException("Предыдущей версии пока нет.");
        if (IsDirty) throw new InvalidOperationException("Перед восстановлением сохраните правки.");
        if (MessageBox.Show(this, "Восстановить предыдущую версию таблицы и её исходные значения?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Change("Восстановление из резервной копии", reason =>
        {
            file = file.RestoreBackup(reason);
            if (mirror) SetSource(null);
            savedCount = 0;
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!RunningCheck && !EndJournalEdit()) { e.Cancel = true; return; }
        if (IsDirty && !RunningCheck)
        {
            if (closeForClientExit)
            {
                Run(Save);
                e.Cancel = IsDirty;
            }
            else
            {
                var answer = MessageBox.Show(this, "Сохранить изменения перед выходом?", Text,
                    MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                if (answer == DialogResult.Yes) Run(Save);
                e.Cancel = answer == DialogResult.Cancel || (answer == DialogResult.Yes && IsDirty);
            }
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            sourceTimer.Dispose();
            filterTimer.Dispose();
            hints.Dispose();
            if (lettering != null) { lettering.Dispose(); lettering = null; }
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

    private object ParseValue(string field, string input)
    {
        if (field == "DT")
        {
            if (String.IsNullOrWhiteSpace(input)) return null;
            return DateTime.ParseExact(input.Trim(), new[] { "dd.MM.yyyy HH:mm:ss.FFFFFFF", "dd.MM.yyyy HH:mm", "dd.MM.yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None);
        }
        if (mirror && (field == "Conc" || field == "RSKO" || field == "SKO" || field == "ProbaConc")) return MirrorSource.ParseNumber(input);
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


