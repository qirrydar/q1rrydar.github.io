using System;
using System.Collections.Generic;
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
        string path = check ? Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".kvantdemo") :
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Учебная таблица.kvantdemo");
        try
        {
            DemoTableFile table = File.Exists(path) ? DemoTableFile.Open(path) :
                DemoTableFile.Create(path, new[] {
                    Example(1, new DateTime(2026, 12, 9, 8, 30, 0), "Cu", 1.2345678901234567),
                    Example(2, new DateTime(2026, 12, 10, 14, 15, 0), "Fe", 2.5),
                    Example(3, new DateTime(2026, 12, 10, 9, 10, 0), "Cu", 0.125)
                });
            using (var window = new DemoWindow(path, table))
            {
                if (check)
                {
                    int result = 1;
                    window.Shown += delegate
                    {
                        window.BeginInvoke(new MethodInvoker(delegate
                        {
                            if (window.CheckVisibleRows() && window.CheckCopySelection()) result = 0;
                            window.Close();
                        }));
                    };
                    Application.Run(window);
                    return result;
                }
                Application.Run(window);
            }
            return 0;
        }
        catch (Exception error)
        {
            if (!check) MessageBox.Show(error.Message, "КВАНТ-2А · Учебный редактор");
            else Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            if (check)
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
    private static readonly string[] Fields = { "DT", "Name", "Element", "Conc", "Razm", "SKO", "ProbaConc", "ProbaRazm" };
    private static readonly string[] Titles = { "Дата и время", "Название", "Элемент", "В образце", "Ед. образца", "СКО", "В пробе", "Ед. пробы" };
    private readonly DataGridView grid = new DataGridView();
    private readonly TextBox search = new TextBox { Width = 170 };
    private readonly TextBox element = new TextBox { Width = 48 };
    private readonly DateTimePicker from = MakeDateFilter();
    private readonly DateTimePicker through = MakeDateFilter();
    private readonly ToolStripStatusLabel status = new ToolStripStatusLabel();
    private readonly string path;
    private DemoTableFile file;
    private int savedCount;

    public DemoWindow(string path, DemoTableFile file)
    {
        this.path = path;
        this.file = file;
        Text = "КВАНТ-2А · Учебная дежурная таблица";
        Width = 1080;
        Height = 470;
        MinimumSize = new System.Drawing.Size(850, 300);
        StartPosition = FormStartPosition.CenterScreen;

        var actions = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
        AddAction(actions, "Изменить", Edit);
        AddAction(actions, "Копировать строки", CopyRows);
        AddAction(actions, "Добавить", Add);
        AddAction(actions, "Удалить", Delete);
        AddAction(actions, "Отменить", () => Change("Отмена", reason => file.Session.Undo(reason)));
        AddAction(actions, "Исходные значения", () => Change("Восстановление исходных значений", reason => file.Session.RestoreOriginal(reason)));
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
        for (int i = 0; i < Fields.Length; i++) grid.Columns.Add(Fields[i], Titles[i]);
        foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex > 0) EditField(e.ColumnIndex - 1);
        };
        var bottom = new StatusStrip();
        bottom.Items.Add(status);
        Controls.Add(grid);
        Controls.Add(bottom);
        Controls.Add(filters);
        Controls.Add(actions);
        RefreshRows();
    }

    public bool CheckVisibleRows()
    {
        return Visible && grid.Visible && grid.Rows.Count == 3 && (int)grid.Rows[0].Cells[0].Value == 2;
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
        var rows = file.Session.View(search.Text, element.Text, start, end);
        foreach (var row in rows)
        {
            var cells = new List<object> { row.Id };
            cells.AddRange(Fields.Select(field => (object)FormatValue(row.Get(field))));
            grid.Rows.Add(cells.ToArray());
        }
        status.Text = String.Format("Учебные данные · Показано {0} · Изменено с открытия {1} · {2}",
            rows.Count, file.Session.ChangedCount, IsDirty ? "Есть несохранённые действия" : "Сохранено");
    }

    private bool IsDirty { get { return file.Session.Audit.Count != savedCount; } }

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
            return DateTime.ParseExact(input.Trim(), new[] { "dd.MM.yyyy HH:mm:ss.FFFFFFF", "dd.MM.yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None);
        }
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
