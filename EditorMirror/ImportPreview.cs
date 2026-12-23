using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed class ImportPreview : Form
{
    private static readonly string[] Keys = { "", "ID", "DT", "Time", "Name", "Element", "Conc", "Razm", "SKO", "RSKO", "ProbaConc", "ProbaRazm",
        "Method", "Procedure", "Calibration", "Replicates" };
    private static readonly string[] Labels = { "Пропустить", "ID записи", "Дата и время *", "Время отдельно", "Название *", "Элемент *",
        "В образце *", "Ед. образца", "СКО", "ОСКО, %", "В пробе", "Ед. пробы",
        "Метод", "Методика", "Калибровка", "Параллельные определения" };
    private readonly DataGridView grid = new DataGridView { Dock = DockStyle.Fill, RowHeadersVisible = false,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        EditMode = DataGridViewEditMode.EditOnEnter, SelectionMode = DataGridViewSelectionMode.CellSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = SystemColors.Window };
    private readonly Label info = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ExportTable table;
    internal uint? DatabaseCount;
    internal ExportMap Map;
    internal IList<Measurement> Records;
    internal string[] Supplied;
    internal ImportMatch Match;
    private string[] matchedFields;
    private int matchedHeader;
    private readonly DemoTableFile destination;

    internal static string ChooseSheet(IWin32Window owner, string[] sheets)
    {
        using (var dialog = new Form { Text = "Лист с дежурной таблицей", ClientSize = new Size(380, 100),
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent })
        {
            var list = new ComboBox { Left = 12, Top = 12, Width = 352, DropDownStyle = ComboBoxStyle.DropDownList };
            list.Items.AddRange(sheets);
            list.SelectedIndex = 0;
            var ok = new Button { Left = 166, Top = 54, Width = 94, Text = "Выбрать", DialogResult = DialogResult.OK };
            var cancel = new Button { Left = 270, Top = 54, Width = 94, Text = "Отмена", DialogResult = DialogResult.Cancel };
            dialog.Controls.AddRange(new Control[] { list, ok, cancel });
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            return dialog.ShowDialog(owner) == DialogResult.OK ? (string)list.SelectedItem : null;
        }
    }

    internal ImportPreview(ExportTable source, string title, bool follow, DemoTableFile destination = null)
    {
        table = source;
        this.destination = destination;
        Text = "Импорт в зеркало · " + title + (table.Sheet == null ? "" : " · " + table.Sheet);
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(Math.Min(940, Screen.PrimaryScreen.WorkingArea.Width),
            Math.Min(530, Screen.PrimaryScreen.WorkingArea.Height));
        MinimumSize = new Size(660, 380);
        Padding = new Padding(12);
        var header = new ComboBox { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
        if (table.Rows.Count == 0) throw new FormatException("Нет данных для импорта.");
        int offset = follow ? 0 : 1;
        if (!follow) header.Items.Add("Без заголовков — включить первую строку");
        int guess = table.Rows.Count == 1 && !follow ? -1 : table.GuessHeader();
        if (!follow && guess >= 0 && !table.Rows[guess].Cells.Any(s => MirrorSource.GuessField(s) != ""))
            guess = -1;
        foreach (var row in table.Rows.Take(100).Take(table.Rows.Count - 1))
            header.Items.Add(row.Number + "   " + String.Join(" / ", row.Cells.Select(s => s.Trim()).Take(4)));
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 5) };
        top.Controls.Add(new Label { AutoSize = true, Text = "Строка заголовков", Margin = new Padding(0, 6, 8, 0) });
        top.Controls.Add(header);
        top.Controls.Add(new Label { AutoSize = true, Text = "* обязательные поля", Margin = new Padding(8, 6, 0, 0) });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Столбец выгрузки", ReadOnly = true, FillWeight = 130 });
        var field = new DataGridViewComboBoxColumn { HeaderText = "Поле зеркала", MinimumWidth = 136, FillWeight = 110 };
        field.Items.AddRange(Labels);
        grid.Columns.Add(field);
        for (int i = 1; i <= 3; i++)
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Пример " + i, ReadOnly = true });
        foreach (DataGridViewColumn col in grid.Columns) col.SortMode = DataGridViewColumnSortMode.NotSortable;
        var ok = new Button { Text = follow ? "Начать отслеживание" : "Импортировать", Width = 158, Height = 32 };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Width = 90, Height = 32 };
        var verify = new Button { Text = "Сверить", Width = 94, Height = 32 };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 40 };
        buttons.Controls.AddRange(new Control[] { cancel, ok, verify });
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 86 };
        bottom.Controls.Add(info);
        bottom.Controls.Add(buttons);
        Controls.Add(grid);
        Controls.Add(top);
        Controls.Add(bottom);
        CancelButton = cancel;
        header.SelectedIndexChanged += delegate { Preview(header.SelectedIndex - offset); };
        grid.CurrentCellDirtyStateChanged += delegate {
            if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e) {
            if (e.RowIndex >= 0 && e.ColumnIndex == 1 && Map != null)
            {
                string label = (string)grid.Rows[e.RowIndex].Cells[1].Value;
                if (label != null) Map.Fields[e.RowIndex] = Keys[Array.IndexOf(Labels, label)];
                UpdateInfo();
            }
        };
        header.SelectedIndex = guess + offset;
        verify.Enabled = destination != null;
        verify.Click += delegate
        {
            try
            {
                ValidateRows();
                MessageBox.Show(this, Comparison(destination), "Сверка до импорта", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Проверьте выгрузку", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        ok.Click += delegate {
            try
            {
                ValidateRows();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Проверьте выгрузку", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
    }

    internal static ImportMatch Resolve(IWin32Window owner, DemoTableFile file, IList<Measurement> rows, bool full)
    {
        return ImportMatch.Create(file,rows,(row,options) => ChooseMeasurement(owner,row,options),full);
    }

    private static Measurement ChooseMeasurement(IWin32Window owner, Measurement row, Measurement[] options)
    {
        using (var dialog = new Form { Text = "Сопоставить измерение без ID", StartPosition = FormStartPosition.CenterParent,
            Size = new Size(Math.Min(960,Screen.PrimaryScreen.WorkingArea.Width),400), MinimumSize = new Size(540,320),
            MinimizeBox = false, Padding = new Padding(8) })
        {
            var instructions = new Label { Dock = DockStyle.Top, Height = 50, Text =
                "Первая строка пришла из выгрузки. Выбери прежнее измерение для обновления или добавь отдельное. " +
                "Локальные правки сохранятся. Отмена остановит всю загрузку." };
            var list = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, RowHeadersVisible = false,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells };
            foreach (var title in new[] { "Строка", "Дата и время", "Название", "Элемент", "С в образце", "Ед.", "СКО", "ОСКО, %", "Определения", "С в пробе", "Методика", "Калибровка" })
                list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (var item in new[] { row }.Concat(options))
                list.Rows.Add(item == row ? "Выгрузка" : "№ " + item.Id, String.Format("{0:dd.MM.yyyy HH:mm:ss}",item.Timestamp),
                    item.Name,item.Element,item.Get("Conc"),item.Get("Razm"),item.Get("SKO"),item.Get("RSKO"),
                    item.Get("Replicates"),item.Get("ProbaConc"),item.Get("Procedure"),item.Get("Calibration"));
            list.Rows[0].Frozen = true;
            list.Rows[0].DefaultCellStyle.BackColor = Color.LightCyan;
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Width = 90, Height = 32, Text = "Отмена", DialogResult = DialogResult.Cancel };
            var add = new Button { Width = 156, Height = 32, Text = "Добавить отдельно", DialogResult = DialogResult.No };
            var link = new Button { Width = 178, Height = 32, Text = "Обновить выбранную", Enabled = false, DialogResult = DialogResult.Yes };
            list.SelectionChanged += delegate { link.Enabled = list.SelectedRows.Count == 1 && list.SelectedRows[0].Index > 0; };
            buttons.Controls.AddRange(new Control[] { cancel, add, link });
            dialog.Controls.AddRange(new Control[] { list, instructions, buttons });
            dialog.CancelButton = cancel;
            var answer = dialog.ShowDialog(owner);
            if (answer == DialogResult.No) return null;
            if (answer == DialogResult.Yes && link.Enabled) return options[list.SelectedRows[0].Index-1];
            throw new OperationCanceledException("Загрузка отменена. Данные не изменены.");
        }
    }

    internal void ValidateRows()
    {
        grid.EndEdit();
        // Reuse the user's choices between «Сверить» and «Импортировать» on this snapshot.
        if (matchedFields != null && matchedHeader == Map.Header && matchedFields.SequenceEqual(Map.Fields)) return;
        matchedFields = null;
        Records = Map.Parse(table, out Supplied);
        Match = destination == null ? null : Resolve(this,destination,Records,false);
        matchedHeader = Map.Header;
        matchedFields = Map.Fields.ToArray();
    }

    internal string Comparison(DemoTableFile destination)
    {
        string result = Compare(destination, Records, Supplied, Map.Fields.Contains("ID"),Match);
        if (!DatabaseCount.HasValue) return result;
        string status = DatabaseCount.Value == Records.Count ?
            "Количество совпало. Проверьте ID и значения." :
            "Количество отличается. Проверьте выборку и диапазон дат в КВАНТ.";
        return "Записей в заголовке FreeMeasures.DB — " + DatabaseCount + Environment.NewLine +
            status + Environment.NewLine + result;
    }

    internal static string Compare(DemoTableFile destination, IList<Measurement> Records, string[] Supplied, bool hasId, ImportMatch match = null)
    {
        if (match == null) match = ImportMatch.Create(destination,Records);
        var local = destination.Session.View().ToDictionary(row => row.Id);
        int added = 0, updated = 0, conflicts = 0, deleted = 0;
        var changed = new HashSet<string>();
        foreach (var row in Records)
        {
            var old = match.Previous(row);
            Measurement current;
            if (old == null)
            {
                added++;
                continue;
            }
            if (!local.TryGetValue(old.Id, out current)) deleted++;
            MirrorSource.CheckBlank(old, current, row, Supplied);
            bool differs = false;
            foreach (string field in MirrorSource.RowFields(row, Supplied))
            {
                if (Equals(old.Get(field), row.Get(field))) continue;
                differs = true;
                changed.Add(field);
                if (current != null && MirrorSource.KeepLocal(old, current, field) &&
                    !Equals(current.Get(field), row.Get(field))) conflicts++;
            }
            if (differs) updated++;
        }
        Func<string, string> label = key => key == "ReplicateNumbers" ? "Номера определений" : Labels[Array.IndexOf(Keys, key)].TrimEnd(' ', '*');
        var lines = new List<string> {
            "Строк в выгрузке — " + Records.Count,
            hasId ? "Все ID заполнены и уникальны в этом файле." :
                "Без ID. Строки сверены по дате, времени, названию, элементу и результатам.",
            "Новых — " + added + ", с изменениями — " + updated + ", совпало — " + (Records.Count - added - updated),
            "Ранее загруженных строк вне выгрузки — " + (destination.SourceRows.Count - Records.Count + added),
            "Локально удалённых среди загружаемых — " + deleted,
            "Конфликтов в ячейках — " + conflicts + ". Локальные правки сохранятся.",
            "Выбранные поля — " + String.Join(", ", Supplied.Select(label))
        };
        if (changed.Count > 0) lines.Add("Изменения в полях — " + String.Join(", ", changed.Select(label)));
        if (Records.Any(r => r.Get("Replicates") != null))
            lines.Add("Для строк с сериями пустые итоги вычисляются по параллельным определениям.");
        else if (!Supplied.Contains("RSKO")) lines.Add("ОСКО не обновляется.");
        return String.Join(Environment.NewLine, lines);
    }

    private void Preview(int header)
    {
        grid.Rows.Clear();
        Map = new ExportMap(table, header);
        for (int i = 0; i < Map.Fields.Length; i++)
        {
            var cells = new object[5];
            cells[0] = header < 0 ? "Столбец " + (i + 1) : (i + 1) + ". " + table.Rows[header].Cells[i];
            cells[1] = Labels[Array.IndexOf(Keys, Map.Fields[i])];
            for (int j = 0; j < 3 && header + 1 + j < table.Rows.Count; j++)
            {
                var line = table.Rows[header + 1 + j];
                cells[j + 2] = line.Cell(i);
                if (line.Numeric.Contains(i) && (Map.Fields[i] == "DT" || Map.Fields[i] == "Time"))
                    try { cells[j + 2] = ExcelExport.Date(line.Cell(i), table.Date1904, Map.Fields[i] == "Time"); }
                    catch (FormatException) { /* Validate the complete sheet on confirmation. */ }
            }
            grid.Rows.Add(cells);
        }
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        bool id = Map.Fields.Contains("ID");
        info.ForeColor = id ? SystemColors.ControlText : Color.SaddleBrown;
        info.Text = "Строк данных — " + (table.Rows.Count - Map.Header - 1) + ". " +
            (id ? "Совпадающие ID обновятся. Выберите выгрузку той же базы." :
                "Без ID зеркало сопоставит строки с исходными измерениями. Спорные совпадения потребуют выбора.");
    }
}
