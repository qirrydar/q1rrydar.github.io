using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private bool refreshing;
    private CheckBox showBottom;
    private readonly DataGridView series = new DataGridView();
    private readonly ToolTip hints = new ToolTip();
    private readonly Panel lower = new Panel { Dock = DockStyle.Bottom };
    private readonly Button markBlank = Classic("Определить"), attachBlank = Classic("Прикрепить"),
        blankList = Classic("Список"), prepare = Classic("Изменить");
    private readonly TextBox[] factors = { new TextBox(), new TextBox(), new TextBox() };
    private readonly Label seriesTitle = new Label { Text = "Параллельные определения:", AutoSize = true };
    private readonly Label infoLine = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly GroupBox blanks = new GroupBox { Text = "Холостые образцы" };
    private readonly GroupBox prep = new GroupBox { Text = "Пробоподготовка" };
    private readonly Label[] factorLabels = { new Label { Text = "Кол-во пробы, г (мл)" },
        new Label { Text = "Объём пробы, (мл)" }, new Label { Text = "К доп. разбавления" } };

    private static Button Classic(string title)
    {
        return new Button { Text = title, FlatStyle = FlatStyle.Standard, UseVisualStyleBackColor = false,
            BackColor = SystemColors.Control, TabStop = true, Margin = Padding.Empty };
    }

    private void JournalStyle(DataGridView table)
    {
        table.BackgroundColor = SystemColors.Window;
        table.EnableHeadersVisualStyles = false;
        table.RowHeadersVisible = true;
        table.RowHeadersWidth = 12;
        table.CellPainting += PaintJournalCell;
        table.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        table.ColumnHeadersHeight = 18;
        table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Raised;
        table.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Raised;
        table.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
        table.ColumnHeadersDefaultCellStyle.ForeColor = SystemColors.ControlText;
        table.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        table.BorderStyle = BorderStyle.Fixed3D;
        table.GridColor = Color.FromArgb(196,196,196);
        table.RowTemplate.Height = 18;
        table.AllowUserToResizeRows = false;
        table.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        table.DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
        table.DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
        table.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        table.ShowCellErrors = false;
    }

    private int FirstJournalColumn
    {
        get { return grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible).Index; }
    }

    private void JournalValue(object sender, DataGridViewCellValueEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= grid.Records.Count) return;
        var row = grid.Records[e.RowIndex];
        if (e.ColumnIndex == 0) e.Value = row.Id;
        else if (e.ColumnIndex <= Fields.Length) e.Value = DisplayValue(row, Fields[e.ColumnIndex - 1]);
        else if (e.ColumnIndex == Fields.Length + 1) e.Value = ExternalId(row);
        else
        {
            Measurement original;
            var local = file.Session.GetRow(row.Id);
            e.Value = local == null ? "Удалено локально" :
                !file.SourceRows.TryGetValue(row.Id, out original) ? "Локальная строка" :
                original.HasSameValues(local) ? "Источник" : viewingSource ? "Есть правки" : "Изменено";
        }
    }

    private Measurement ChangedField(int index, int column)
    {
        if (viewingSource || index < 0 || index >= grid.Records.Count || column < 1 || column > Fields.Length)
            return null;
        var row = grid.Records[index];
        Measurement original;
        if (!file.SourceRows.TryGetValue(row.Id, out original) || ReferenceEquals(original, row)) return null;
        string field = Fields[column - 1];
        return Equals(FieldValue(original, field), FieldValue(row, field)) ? null : original;
    }

    private void ConfigureJournalGrid()
    {
        lettering = new JournalLettering();
        Font = new Font("Microsoft Sans Serif", 11f, GraphicsUnit.Pixel);
        ShowIcon = false;
        MinimizeBox = MaximizeBox = false;
        MinimumSize = new Size(590, 445);
        ClientSize = new Size(600, Math.Min(512,Screen.PrimaryScreen.WorkingArea.Height - 44));
        JournalStyle(grid);
        grid.VirtualMode = true;
        grid.CellValueNeeded += JournalValue;
        grid.CellToolTipTextNeeded += delegate(object sender, DataGridViewCellToolTipTextNeededEventArgs e) {
            var original = ChangedField(e.RowIndex, e.ColumnIndex);
            if (original != null) e.ToolTipText = "В источнике: " + DisplayValue(original, Fields[e.ColumnIndex - 1]);
        };
        grid.AccessibleName = "Дежурная таблица";
        grid.AllowUserToOrderColumns = false;
        int[] widths = { 65,65,84,51,66,77,53,65,78,73,77,77,82 };
        for (int i = 0; i < widths.Length; i++)
            grid.Columns[Fields[i]].Width = widths[i];
        grid.ColumnHeaderMouseClick += delegate(object s, DataGridViewCellMouseEventArgs e) {
            if (e.ColumnIndex == grid.Columns["DT"].Index || e.ColumnIndex == grid.Columns["Time"].Index)
            {
                if (!EndJournalEdit()) return;
                oldestFirst = !oldestFirst;
                RefreshRows();
            }
        };
        grid.CurrentCellChanged += delegate { if (!refreshing) LoadDetails(); };
        grid.CellBeginEdit += delegate { rejectedEdit = null; };
        grid.CellParsing += ParseEdit;
        grid.DataError += EditError;
        grid.CellFormatting += delegate(object sender, DataGridViewCellFormattingEventArgs e) {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Value == null) return;
            if (ChangedField(e.RowIndex, e.ColumnIndex) != null) e.CellStyle.BackColor = Color.PaleGoldenrod;
            var field = grid.Columns[e.ColumnIndex].Name;
            if (field != "Conc" && field != "ProbaConc" && field != "SKO" && field != "RSKO") return;
            var text = e.Value as string;
            if (text == null || text.Length <= 9) return;
            double number;
            if (Double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out number))
            {
                e.Value = Math.Abs(number) >= 0.0001 && Math.Abs(number) < 10000 ?
                    number.ToString("0.####") : number.ToString("G5");
                e.FormattingApplied = true;
            }
        };
        grid.EditingControlShowing += delegate(object sender, DataGridViewEditingControlShowingEventArgs e) {
            var editor = e.Control as TextBox;
            if (editor == null || grid.CurrentCell == null) return;
            string value = Convert.ToString(grid.CurrentCell.Value);
            if (editor.Text == value) return;
            editor.Text = value;
            editor.SelectAll();
        };
        grid.CellEndEdit += delegate(object s, DataGridViewCellEventArgs e) {
            if (!refreshing && e.RowIndex >= 0) UpdateLocalLine(grid.Rows[e.RowIndex]);
        };
        grid.CellEndEdit += ShowEditError;
        grid.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs e) {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            var target = grid.Rows[e.RowIndex];
            var selection = target.Selected ? grid.SelectedRows.Cast<DataGridViewRow>().ToArray() : null;
            grid.CurrentCell = target.Cells[e.ColumnIndex < 0 ? FirstJournalColumn : e.ColumnIndex];
            if (selection != null)
                foreach (var row in selection) row.Selected = true;
        };
    }

    private void BuildJournal(ToolStrip modes, FlowLayoutPanel filters, ToolStrip sources, StatusStrip bottom)
    {
        SuspendLayout();
        Padding = new Padding(8, 0, 7, 0);
        modes.Visible = actions.Visible = filters.Visible = sources.Visible = false;
        var bar = new Panel { Dock = DockStyle.Top, Height = 37, AccessibleName = "Команды дежурной таблицы" };
        var view = Classic("Вид ▾");
        var choose = Classic("Выборка");
        var delete = Classic("Удаление");
        var print = Classic("Печать");
        var excel = Classic("Excel");
        var quality = Classic("Контроль качества");
        var exit = Classic("Выход");
        var keys = new[] { view, choose, delete, print, excel, quality, exit };
        int[] widths = { 72,72,72,72,72,113,72 };
        foreach (var button in keys) StyleButton(button,false);
        bar.Controls.AddRange(keys);
        showBottom = new CheckBox { Checked = false, AccessibleName = "Нижняя панель",
            CheckAlign = ContentAlignment.MiddleCenter };
        bottom.Visible = false;
        hints.SetToolTip(showBottom, "Показать или скрыть нижнюю панель и полный заголовок");
        showBottom.CheckedChanged += delegate { bottom.Visible = showBottom.Checked; UpdateJournalTitle(); };
        bar.Controls.Add(showBottom);
        Action arrange = delegate {
            int available = Math.Max(0, bar.ClientSize.Width - 32);
            showBottom.SetBounds(available, 2, 32, 24);
            double scale = Math.Min(1, (double)available / widths.Sum());
            int x = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                int width = (int)(widths[i] * scale);
                keys[i].SetBounds(x, 3, width, 22);
                x += width;
            }
        };
        bar.Resize += delegate { arrange(); };
        arrange();
        var menu = new ContextMenuStrip();
        view.ContextMenuStrip = menu;
        view.Click += delegate { menu.Show(view, new Point(0, view.Height)); };
        Action<string, Control> toggle = (title, panel) => {
            var item = new ToolStripMenuItem(title) { CheckOnClick = true };
            item.CheckedChanged += delegate { panel.Visible = item.Checked; };
            menu.Items.Add(item);
        };
        menu.Items.Add("Получить всё из КВАНТ", null, delegate { Run(() => FetchKvant(true)); });
        toggle("КВАНТ и импорт", sources);
        toggle("Правка, копии и журнал", actions);
        toggle("Сравнение с источником", modes);
        var report = new ToolStripMenuItem("Загрузить серии для нескольких проб");
        report.DropDownItems.Add("Из файла…", null, delegate { Run(() => LoadSeriesReport(0)); });
        report.DropDownItems.Add("С активного листа Excel", null, delegate { Run(() => LoadSeriesReport(1)); });
        report.DropDownItems.Add("Из буфера обмена", null, delegate { Run(() => LoadSeriesReport(2)); });
        menu.Items.Add(report);
        menu.Items.Add("Сверить итоги с серией…", null, delegate { Run(CompareSeries); });
        var sync = new ToolStripMenuItem("Автообновление");
        sync.DropDownItems.Add("Следить за файлом…", null, delegate { Run(() => ChooseSource(true)); });
        sync.DropDownItems.Add("Запомнить для следующих запусков", null, delegate { Run(RememberWatch); });
        sync.DropDownItems.Add("Остановить и забыть файл", null, delegate { Run(StopWatch); });
        menu.Items.Add(sync);
        menu.Items.Add("Сбросить фильтры", null, delegate { Run(ResetFilters); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Мои правки", null, delegate { SetView(false); });
        menu.Items.Add("Исходные значения", null, delegate { SetView(true); });
        menu.Items.Add("Создать ярлык «КВАНТ + зеркало»…", null, delegate { Run(CreateJointShortcut); });
        menu.Items.Add("Сохранить     Ctrl+S", null, delegate { Run(Save); });
        menu.Items.Add("Журнал изменений", null, delegate { Run(ShowHistory); });
        var columns = new ToolStripMenuItem("Столбцы");
        foreach (var column in grid.Columns.Cast<DataGridViewColumn>().Skip(1))
        {
            var c = column;
            var text = c.Name == "Razm" ? "Размерность образца" : c.Name == "ProbaRazm" ? "Размерность пробы" : c.HeaderText;
            var item = new ToolStripMenuItem(text) { CheckOnClick = true, Checked = c.Visible };
            item.CheckedChanged += delegate {
                if (!item.Checked && grid.Columns.GetColumnCount(DataGridViewElementStates.Visible) == 1) { item.Checked = true; return; }
                c.Visible = item.Checked;
            };
            columns.DropDownItems.Add(item);
        }
        menu.Items.Add(columns);
        choose.Click += delegate {
            filters.Visible = !filters.Visible;
            if (filters.Visible) search.Focus(); else ResetFilters();
        };
        delete.Click += delegate { Run(() => { RequireLocal(); Delete(); }); };
        print.Click += delegate { Run(PrintJournal); };
        excel.Click += delegate { Run(ExportJournal); };
        quality.Click += delegate { Run(Quality); };
        exit.Click += delegate { Close(); };
        grid.ContextMenuStrip = new ContextMenuStrip();
        var rows = grid.ContextMenuStrip.Items;
        rows.Add("Добавить строку     Ins", null, delegate { Run(() => { RequireLocal(); AddLocal(); }); });
        rows.Add("Изменить выбранные строки…", null, delegate { Run(() => { RequireLocal(); Edit(); }); });
        rows.Add("Копировать строки     Ctrl+C", null, delegate { Run(CopyRows); });
        rows.Add("Выделить все образцы     Ctrl+A", null, delegate { grid.SelectAll(); });
        rows.Add("Отменить действие     Ctrl+Z", null, delegate { Run(UndoLocal); });
        rows.Add("Вернуть из источника", null, delegate { Run(RevertSelection); });
        rows.Add("Журнал изменений", null, delegate { Run(ShowHistory); });

        var switchMode = new ToolStripButton("Исходные");
        switchMode.Click += delegate { SetView(!viewingSource); };
        bottom.Items.Insert(0, switchMode);
        bottom.Items.Insert(1, new ToolStripButton("Сохранить", null, delegate { Run(Save); }));
        bottom.Items.Insert(2, new ToolStripButton("+ Строка", null, delegate { Run(() => { RequireLocal(); AddLocal(); }); }));
        bottom.Items.Insert(3, new ToolStripButton("Получить всё из КВАНТ", null, delegate { Run(() => FetchKvant(true)); }));
        bottom.Font = SystemFonts.MessageBoxFont;
        status.AutoSize = true;
        TextChanged += delegate { switchMode.Text = viewingSource ? "Мои правки" : "Исходные"; };
        Controls.Add(bar);
        Controls.Add(lower);
        lower.BringToFront();
        grid.BringToFront();
        BuildDetails();
        Resize += delegate { LayoutDetails(); };
        lower.Resize += delegate { ArrangeDetails(); };
        LayoutDetails();
        ResumeLayout(true);
    }

    private void BuildDetails()
    {
        JournalStyle(series);
        series.AllowUserToAddRows = series.AllowUserToDeleteRows = false;
        series.Columns.Add("N", "N");
        series.Columns[0].ReadOnly = true;
        series.RowTemplate.Height = 21;
        series.Columns[0].Width = 61;
        series.Columns.Add("Value", "Концентрация");
        series.Columns[1].Width = 154;
        foreach (DataGridViewColumn c in series.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        series.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        series.AccessibleName = "Параллельные определения";
        series.CellBeginEdit += delegate { rejectedEdit = null; };
        series.CellParsing += ParseEdit;
        series.DataError += EditError;
        series.CellEndEdit += FinishReplicate;
        series.CellEndEdit += ShowEditError;
        series.KeyDown += SeriesKey;
        series.ContextMenuStrip = new ContextMenuStrip();
        var add = series.ContextMenuStrip.Items.Add("Добавить строку", null, delegate { Run(AddReplicate); });
        series.ContextMenuStrip.Opening += delegate { add.Enabled = !series.ReadOnly; };
        series.ContextMenuStrip.Items.Add("Вставить серию     Ctrl+V", null, delegate { Run(PasteSeries); });
        series.ContextMenuStrip.Items.Add("Удалить выбранные     Del", null, delegate { Run(RemoveReplicates); });
        series.ContextMenuStrip.Items.Add("Сверить итоги с серией…", null, delegate { Run(CompareSeries); });
        series.ContextMenuStrip.Items.Add("Пересчитать по серии", null, delegate { Run(Recalculate); });
        series.ContextMenuStrip.Items.Add("Скопировать значения", null, delegate { Run(CopySeries); });
        series.ContextMenuStrip.Items.Add("Отчёт для нескольких проб…", null, delegate { Run(() => LoadSeriesReport(0)); });
        var detailFont = new Font("Microsoft Sans Serif", 13f, GraphicsUnit.Pixel);
        series.Font = detailFont;
        var bold = new Font(detailFont, FontStyle.Bold);
        seriesTitle.Font = blanks.Font = prep.Font = bold;
        markBlank.Font = attachBlank.Font = blankList.Font = prepare.Font = detailFont;
        foreach (var button in new[] { markBlank,attachBlank,blankList,prepare }) StyleButton(button,true);
        blanks.Controls.AddRange(new Control[] { markBlank, attachBlank, blankList });
        markBlank.Click += delegate { Run(DefineBlank); };
        attachBlank.Click += delegate { Run(AttachBlank); };
        blankList.Click += delegate { Run(ListBlanks); };
        prepare.Click += delegate { Run(PrepareSample); };
        prep.Controls.Add(prepare);
        for (int i = 0; i < factors.Length; i++)
        {
            factorLabels[i].Font = factors[i].Font = detailFont;
            factors[i].AutoSize = false;
            factors[i].ReadOnly = true;
            factors[i].BackColor = SystemColors.Window;
            factors[i].AccessibleName = factorLabels[i].Text;
            prep.Controls.Add(factorLabels[i]);
            prep.Controls.Add(factors[i]);
        }
        hints.SetToolTip(series, "Правый клик → Добавить строку. Ctrl+V — вставить серию из Excel. Del — удалить.");
        hints.SetToolTip(markBlank, "Назначить выбранную строку холостым образцом или снять назначение");
        hints.SetToolTip(attachBlank, "Применить значение холостого образца к выбранным строкам");
        lower.Controls.AddRange(new Control[] {seriesTitle, series, blanks, prep, infoLine});
    }

    private void LayoutDetails()
    {
        lower.Height = Math.Min(262, Math.Max(202, (int)(ClientSize.Height * 0.395)));
        ArrangeDetails();
    }

    private void ArrangeDetails()
    {
        int w = lower.ClientSize.Width;
        if (w < 400) return;
        int h = lower.ClientSize.Height, x = (int)Math.Round(w * 272.0 / 585), right = w - x;
        seriesTitle.Location = new Point(0, 7);
        series.SetBounds(0, 31, x - 15, h - (infoLine.Text.Length == 0 ? 41 : 53));
        infoLine.SetBounds(0, h - 22, x - 4, 20);
        blanks.SetBounds(x, 7, right, 57);
        int bw = (right - 46) / 3;
        for (int i = 0; i < 3; i++)
            blanks.Controls[i].SetBounds(16 + i * (bw + 7), 20, bw, 25);
        prep.SetBounds(x, 63, right, h - 73);
        int step = Math.Min(34, (prep.Height - 57) / 3);
        for (int i = 0; i < factors.Length; i++)
        {
            factorLabels[i].SetBounds(8, 24 + i * step, right - 118, 20);
            factors[i].SetBounds(right - 105, 24 + i * step, 81, 24);
        }
        prepare.SetBounds((right - 89) / 2, prep.Height - 33, 89, 25);
    }
}
