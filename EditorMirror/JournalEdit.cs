using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private static readonly string[] DetailFields = { "Replicates", "Amount", "AmountUnit", "Volume", "Dilution", "IsBlank", "BlankName", "BlankConc", "ManualResult" };
    private static readonly string[] DetailTitles = { "Параллельные определения", "Количество", "Ед. количества", "Объём", "Разбавление", "Холостой образец", "Прикреплённый образец", "Холостая концентрация", "Ручной результат" };
    private bool syncingDetails;
    private int? detailId;
    private bool EditingJournal { get { return mirror && (grid.IsCurrentCellInEditMode || series.IsCurrentCellInEditMode); } }
    private string rejectedEdit;
    private bool EndJournalEdit()
    {
        if (!EditingJournal) return true;
        rejectedEdit = null;
        return (!grid.IsCurrentCellInEditMode || grid.EndEdit()) &&
            (!series.IsCurrentCellInEditMode || series.EndEdit()) && rejectedEdit == null;
    }

    private void ParseEdit(object sender, DataGridViewCellParsingEventArgs e)
    {
        var table = (DataGridView)sender;
        rejectedEdit = null;
        try
        {
            if (table == series) ValidateReplicate(sender, e);
            else ValidateMainCell(sender, e);
        }
        catch (Exception error)
        {
            // EndEdit can call CellParsing directly, without CellValidating or DataError.
            rejectedEdit = "Ввод отменён. " + error.GetBaseException().Message;
            e.Value = table[e.ColumnIndex, e.RowIndex].Value;
            e.ParsingApplied = true;
        }
    }

    private void ShowEditError(object sender, DataGridViewCellEventArgs e)
    {
        if (rejectedEdit == null) return;
        status.Text = status.ToolTipText = rejectedEdit;
        if (!RunningCheck) hints.Show(rejectedEdit, (Control)sender, 12, 30, 5500);
    }

    private void RequireLocal()
    {
        if (viewingSource) throw new InvalidOperationException("Для изменения локальной копии нажмите «Вид» → «Мои правки».");
    }

    private void UndoLocal()
    {
        RequireLocal();
        if (file.Session.CanUndo) { file.Session.Undo("Отмена локальной правки"); SetView(false); }
    }

    private Measurement SelectedRecord()
    {
        if (grid.CurrentRow == null || grid.CurrentRow.Cells[0].Value == null) return null;
        int id = (int)grid.CurrentRow.Cells[0].Value;
        Measurement row;
        if (!viewingSource) return file.Session.GetRow(id);
        return file.SourceRows.TryGetValue(id, out row) ? row : null;
    }

    private object FieldValue(Measurement row, string field)
    {
        if (!mirror || (field != "Time" && field != "DT")) return row.Get(field);
        if (!row.Timestamp.HasValue) return null;
        return row.Timestamp.Value.ToString(field == "Time" ? "H:mm:ss.FFFFFFF" : "dd.MM.yyyy", CultureInfo.InvariantCulture);
    }

    private string DisplayValue(Measurement row, string field)
    {
        return FormatValue(FieldValue(row, field));
    }

    private Measurement EditCell(Measurement row, string field, string input)
    {
        if (field == "DT")
        {
            if (String.IsNullOrWhiteSpace(input)) return row.WithValue("DT", null);
            var date = DateTime.ParseExact(input.Trim(), new[] { "d.M.yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None);
            return row.WithValue("DT", date.Add((row.Timestamp ?? date).TimeOfDay));
        }
        if (field == "Time")
        {
            if (!row.Timestamp.HasValue) throw new FormatException("Сначала введите дату.");
            var time = DateTime.ParseExact(input.Trim(), new[] { "H:mm", "H:mm:ss.FFFFFFF" }, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault);
            return row.WithValue("DT", row.Timestamp.Value.Date.Add(time.TimeOfDay));
        }
        object value = ParseValue(field, input);
        if (Equals(value, row.Get(field))) return row;
        if ((field == "Element" || field == "Razm") && row.Get("BlankConc") != null)
            throw new InvalidOperationException("Сначала отключите холостой образец через «Список».");
        if ((field == "SKO" || field == "RSKO") && value != null && (double)value < 0)
            throw new FormatException("Отклонение не может быть отрицательным.");
        row = row.WithValue(field, value);
        // Keep the latest explicit sample value when the user turns off the correction.
        if (row.Get("SampleStored") != null)
        {
            if (field == "ProbaConc") row = row.WithValue("StoredConc", value);
            if (field == "ProbaRazm") row = row.WithValue("StoredUnit", value);
        }
        if (field == "Conc" || field == "SKO")
        {
            double? mean = (double?)row.Get("Conc"), sigma = (double?)row.Get("SKO");
            double? relative = mean.HasValue && mean != 0 && sigma.HasValue ?
                (double?)(sigma.Value / Math.Abs(mean.Value) * 100) : null;
            if (relative.HasValue && double.IsInfinity(relative.Value)) throw new FormatException("ОСКО выходит за пределы чисел.");
            row = row.WithValue("RSKO", relative);
        }
        if (row.Get("Replicates") != null && (field == "Conc" || field == "SKO" || field == "RSKO"))
            row = row.WithValue("ManualResult", true);
        return field == "Conc" || field == "Razm" ? JournalMath.Prepare(row) : row;
    }

    private void EditError(object sender, DataGridViewDataErrorEventArgs e)
    {
        e.ThrowException = false;
        e.Cancel = true;
        status.Text = e.Exception.GetBaseException().Message + "  Esc — отменить";
        status.ToolTipText = status.Text;
    }

    private void ValidateMainCell(object sender, DataGridViewCellParsingEventArgs e)
    {
        if (refreshing || viewingSource || e.RowIndex < 0 || e.ColumnIndex <= 0 || e.ColumnIndex > Fields.Length) return;
        string field = Fields[e.ColumnIndex - 1];
        int id = (int)grid.Rows[e.RowIndex].Cells[0].Value;
        file.Session.Transform(new[] { id }, row => EditCell(row, field, Convert.ToString(e.Value)),
            "Правка ячейки · " + Titles[e.ColumnIndex - 1]);
        e.ParsingApplied = true;
    }

    private void UpdateLocalLine(DataGridViewRow line)
    {
        if (viewingSource || line == null || line.Cells[0].Value == null) return;
        int id = (int)line.Cells[0].Value;
        var local = file.Session.GetRow(id);
        if (local == null) return;
        Measurement baseline;
        file.SourceRows.TryGetValue(id, out baseline);
        line.Tag = local;
        foreach (string field in Fields)
        {
            var cell = line.Cells[field];
            cell.Value = DisplayValue(local, field);
            bool edited = baseline != null && !Equals(FieldValue(baseline,field), FieldValue(local,field));
            cell.Style.BackColor = edited ? Color.PaleGoldenrod : Color.Empty;
            cell.Style.SelectionBackColor = Color.Empty;
            cell.ToolTipText = edited ? "В источнике: " + DisplayValue(baseline,field) : "";
        }
        line.Cells["State"].Value = baseline == null ? "Локальная строка" : baseline.HasSameValues(local) ? "Источник" : "Изменено";
        status.Text = "Мои правки · Строк: " + grid.Rows.Count + (IsDirty ? " · Не сохранено" : " · Сохранено");
        ShowFactors(local);
    }

    private void ShowFactors(Measurement row)
    {
        string[] fields = { "Amount", "Volume", "Dilution" };
        for (int i = 0; i < fields.Length; i++)
            factors[i].Text = row == null ? "" : FormatValue(row.Get(fields[i]) ?? 1d);
        factorLabels[0].Text = row == null || row.Get("AmountUnit") == null ? "Кол-во пробы, г (мл)" : "Кол-во пробы, " + row.Get("AmountUnit");
        string info = "";
        if (row != null)
        {
            if (row.Get("ManualResult") != null) info = "Ручная правка · пересчёт через меню серии";
            else if (row.Get("IsBlank") != null) info = "Холостой образец";
            else if (row.Get("BlankConc") != null) info = "Холостой · " + row.Get("BlankName") + " (" + FormatValue(row.Get("BlankConc")) + ")";
            else if (viewingSource) info = "Только чтение · «Вид» → «Мои правки»";
            else if (row.Get("Replicates") == null) info = "Правый клик → Добавить строку";
        }
        if (infoLine.Text != info) { infoLine.Text = info; ArrangeDetails(); }
        hints.SetToolTip(infoLine, info);
    }

    private void LoadDetails()
    {
        if (!mirror || syncingDetails || series.IsCurrentCellInEditMode) return;
        syncingDetails = true;
        try
        {
            var row = SelectedRecord();
            detailId = row == null ? (int?)null : row.Id;
            series.Rows.Clear();
            bool canEdit = row != null && !viewingSource;
            series.ReadOnly = !canEdit;
            series.Columns[0].ReadOnly = true;
            prepare.Enabled = markBlank.Enabled = attachBlank.Enabled = canEdit;
            blankList.Enabled = row != null;
            if (row != null)
            {
                var values = JournalMath.Decode((string)row.Get("Replicates"));
                int[] numbers = SeriesNumbers(row,values.Length);
                for (int i = 0; i < values.Length; i++) series.Rows.Add(numbers[i], FormatValue(values[i]));
                if (series.Rows.Count != 0) series.CurrentCell = series.Rows[0].Cells[1];
            }
            ShowFactors(row);
        }
        finally { syncingDetails = false; }
    }

    private static int[] SeriesNumbers(Measurement row, int length)
    {
        string raw = (string)row.Get("ReplicateNumbers");
        if (raw == null) return Enumerable.Range(1,length+1).ToArray();
        var numbers = raw.Split(';').Select(Int32.Parse).ToArray();
        if (numbers.Length != length) return Enumerable.Range(1,length+1).ToArray();
        return numbers.Concat(new[] { numbers.Last()+1 }).ToArray();
    }

    private void ApplySeries(double[] values, string reason, string numbers = null)
    {
        RequireLocal();
        if (!detailId.HasValue || SelectedRecord() == null || SelectedRecord().Id != detailId.Value)
            throw new InvalidOperationException("Выберите строку в верхней таблице.");
        file.Session.Transform(new[] { detailId.Value }, row => JournalMath.Series(row, values).WithValue("ReplicateNumbers",numbers), reason);
        UpdateLocalLine(grid.CurrentRow);
    }

    private void AddReplicate()
    {
        RequireLocal();
        var row = SelectedRecord();
        if (row == null || row.Id != detailId) return;
        int count = JournalMath.Decode((string)row.Get("Replicates")).Length;
        if (series.Rows.Count == count) series.Rows.Add(SeriesNumbers(row,count)[count], "");
        series.Focus();
        series.CurrentCell = series.Rows[count].Cells[1];
        if (!series.BeginEdit(true)) LoadDetails();
    }

    private void ValidateReplicate(object sender, DataGridViewCellParsingEventArgs e)
    {
        if (syncingDetails || viewingSource || e.ColumnIndex != 1 || !detailId.HasValue) return;
        var values = JournalMath.Decode((string)file.Session.GetRow(detailId.Value).Get("Replicates")).ToList();
        var text = Convert.ToString(e.Value);
        if (String.IsNullOrWhiteSpace(text))
        {
            if (e.RowIndex == values.Count) return;
            values.RemoveAt(e.RowIndex);
        }
        else if (e.RowIndex == values.Count) values.Add(JournalMath.Number(text));
        else
        {
            double next = JournalMath.Number(text);
            if (next == values[e.RowIndex]) { e.ParsingApplied = true; return; }
            values[e.RowIndex] = next;
        }
        var before = file.Session.GetRow(detailId.Value);
        string numbers = (string)before.Get("ReplicateNumbers");
        if (numbers != null)
        {
            var ids = numbers.Split(';').ToList();
            if (values.Count < ids.Count) ids.RemoveAt(e.RowIndex);
            if (values.Count > ids.Count) ids.Add((Int32.Parse(ids.Last())+1).ToString());
            numbers = ids.Count == 0 ? null : String.Join(";",ids);
        }
        ApplySeries(values.ToArray(), "Правка параллельного определения № " + series.Rows[e.RowIndex].Cells[0].Value,numbers);
        e.ParsingApplied = true;
    }

    private void FinishReplicate(object sender, DataGridViewCellEventArgs e)
    {
        if (syncingDetails || !detailId.HasValue || viewingSource) return;
        // Don't clear rows while WinForms is navigating away from an edit.
        var row = file.Session.GetRow(detailId.Value);
        if (row == null) return;
        var values = JournalMath.Decode((string)row.Get("Replicates"));
        var numbers = SeriesNumbers(row,values.Length);
        for (int i = 0; i < series.Rows.Count; i++)
        {
            if (i < numbers.Length) series.Rows[i].Cells[0].Value = numbers[i];
            series.Rows[i].Cells[1].Value = i < values.Length ? FormatValue(values[i]) : "";
        }
        if (series.Rows.Count > values.Length && IsHandleCreated)
            BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) LoadDetails(); }));
    }

    private void Recalculate()
    {
        var row = SelectedRecord();
        if (row == null || row.Get("Replicates") == null) throw new InvalidOperationException("Сначала введите серию.");
        ApplySeries(JournalMath.Decode((string)row.Get("Replicates")), "Пересчёт по параллельным определениям",(string)row.Get("ReplicateNumbers"));
        LoadDetails();
    }

    private void PasteSeries()
    {
        RequireLocal();
        var values = JournalMath.ClipboardValues(Clipboard.GetText());
        if (values.Length == 0) return;
        if (series.Rows.Count > 0 && MessageBox.Show(this, "Заменить текущую серию и пересчитать результат?",
            "Параллельные определения", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        ApplySeries(values, "Вставка серии из буфера");
        LoadDetails();
    }

    private void CopySeries()
    {
        var row = SelectedRecord();
        if (row == null) return;
        var values = JournalMath.Decode((string)row.Get("Replicates"));
        if (values.Length != 0) Clipboard.SetText(String.Join(Environment.NewLine, values.Select(x => FormatValue(x))));
    }

    private void RemoveReplicates()
    {
        RequireLocal();
        var row = SelectedRecord();
        if (row == null) return;
        var values = JournalMath.Decode((string)row.Get("Replicates"));
        var indices = series.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).ToArray();
        if (!indices.Any(i => i < values.Length)) return;
        var remaining = Enumerable.Range(0,values.Length).Except(indices).ToArray();
        var numbers = SeriesNumbers(row,values.Length);
        ApplySeries(remaining.Select(i => values[i]).ToArray(), "Удаление параллельных определений",
            remaining.Length == 0 || row.Get("ReplicateNumbers") == null ? null : String.Join(";",remaining.Select(i => numbers[i])));
        LoadDetails();
    }

    private void SeriesKey(object sender, KeyEventArgs e)
    {
        if (e.KeyData == (Keys.Control | Keys.V)) Run(PasteSeries);
        else if (e.KeyData == (Keys.Control | Keys.C)) Run(delegate {
            var cells = series.SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index)
                .Select(r => Convert.ToString(r.Cells[1].Value)).Where(s => s.Length > 0).ToArray();
            if (cells.Length > 0) Clipboard.SetText(String.Join(Environment.NewLine, cells));
        });
        else if (e.KeyData == Keys.Delete) Run(RemoveReplicates);
        else return;
        e.SuppressKeyPress = true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keys)
    {
        if (!mirror) return base.ProcessCmdKey(ref msg, keys);
        if (keys == Keys.Escape && series.IsCurrentCellInEditMode)
        {
            series.CancelEdit();
            series.EndEdit();
        }
        else if (keys == (Keys.Control | Keys.S)) Run(Save);
        else if (EditingJournal || search.Focused || element.Focused) return base.ProcessCmdKey(ref msg, keys);
        else if (keys == (Keys.Control | Keys.Z)) Run(UndoLocal);
        else if (keys == Keys.Insert) Run(() => { RequireLocal(); AddLocal(); });
        else if (keys == Keys.Delete && grid.Focused) Run(() => { RequireLocal(); Delete(); });
        else if (keys == (Keys.Control | Keys.P)) Run(PrintJournal);
        else return base.ProcessCmdKey(ref msg, keys);
        return true;
    }
}
