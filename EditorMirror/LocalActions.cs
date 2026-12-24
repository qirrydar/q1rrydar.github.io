using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private static string ExternalId(Measurement row)
    {
        string key = row.Get(MirrorSource.SourceKey) as string;
        return key != null && key.StartsWith("id:", StringComparison.Ordinal) ? key.Substring(3) : "";
    }

    private void ResetFilters()
    {
        search.Clear();
        element.Clear();
        from.Checked = through.Checked = differences.Checked = false;
        RefreshRows();
    }

    private void AddLocal()
    {
        using (var prompt = new EditPrompt("Новая локальная строка · название образца", ""))
        {
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            if (String.IsNullOrWhiteSpace(prompt.Value)) throw new FormatException("Укажите название образца.");
            int id = checked(Math.Min(0, file.Session.View().Select(r => r.Id)
                .Concat(file.History().SelectMany(a => a.Changes).Select(c => c.Id)).DefaultIfEmpty().Min()) - 1);
            var fields = Fields.Where(field => field != "Time").ToDictionary(field => field, field => (object)null);
            fields["Name"] = prompt.Value;
            file.Session.Add(new Measurement(id, fields), prompt.Reason);
            ResetFilters();
            var row = grid.Rows.Cast<DataGridViewRow>().First(r => (int)r.Cells[0].Value == id);
            grid.ClearSelection();
            grid.CurrentCell = row.Cells[FirstJournalColumn];
            row.Selected = true;
        }
    }

    private void RevertSelection()
    {
        var ids = new HashSet<int>(SelectedIds());
        var local = file.Session.View().ToDictionary(row => row.Id);
        var rows = file.SourceRows.Values.Where(row => ids.Contains(row.Id) &&
            (!local.ContainsKey(row.Id) || !row.HasSameValues(local[row.Id]))).ToList();
        if (rows.Count == 0)
            throw new InvalidOperationException("Выберите изменённые строки. Удалённые строки доступны в «Исходных значениях».");
        Change("Заменить локальные строки исходными · " + rows.Count, reason =>
            file.Session.RevertRows(rows, "Возврат из источника · " + reason));
        SetView(false);
    }

    private void SaveSeparate()
    {
        using (var dialog = new SaveFileDialog { Filter = "Копия зеркала|*.kvantdemo", DefaultExt = "kvantdemo",
            FileName = "KvantMirror-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".kvantdemo",
            Title = "Сохранить данные и журнал в новый файл", RestoreDirectory = true })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            file.SaveCopy(dialog.FileName);
            sourceStatus.Text = "Копия сохранена · " + Path.GetFileName(dialog.FileName);
            sourceStatus.ToolTipText = dialog.FileName;
        }
    }

    private static void OpenWorkspace(string fileName)
    {
        Program.ValidateWorkspace(fileName);
        using (LaunchSafety.Start(Application.ExecutablePath, "\"" + fileName + "\"")) { }
    }

    private void NewWorkspace()
    {
        using (var dialog = new SaveFileDialog { Filter = "Таблица зеркала|*.kvantdemo", DefaultExt = "kvantdemo",
            FileName = "Table-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".kvantdemo",
            Title = "Пустая таблица для другой базы", RestoreDirectory = true })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            Program.ValidateWorkspace(dialog.FileName);
            DemoTableFile.Create(dialog.FileName, new Measurement[0]);
            OpenWorkspace(dialog.FileName);
        }
    }

    private void OpenSeparate()
    {
        using (var dialog = new OpenFileDialog { Filter = "Копия зеркала|*.kvantdemo", RestoreDirectory = true })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (String.Equals(Path.GetFullPath(path), dialog.FileName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Этот файл уже открыт в текущем окне.");
            OpenWorkspace(dialog.FileName);
        }
    }

    private IEnumerable<string[]> HistoryRows(HashSet<int> selected = null)
    {
        foreach (var entry in file.History())
        {
            string time = entry.UtcTime.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
            if (selected == null && entry.Changes.Count == 0)
                yield return new[] { time, "", "Без изменений", "", "", entry.Reason };
            foreach (var change in entry.Changes)
            {
                if (selected != null && !selected.Contains(change.Id)) continue;
                var row = change.After ?? change.Before;
                var id = ExternalId(row);
                string label = id == "" ? "Лок. № " + row.Id : "ID " + id;
                string prefix = change.Before == null ? "Добавление · " : change.After == null ? "Удаление · " : "";
                for (int i = 0; i < Fields.Length + DetailFields.Length; i++)
                {
                    string field = i < Fields.Length ? Fields[i] : DetailFields[i - Fields.Length];
                    string title = i < Fields.Length ? Titles[i] : DetailTitles[i - Fields.Length];
                    if (field == "Razm") title += " образца";
                    if (field == "ProbaRazm") title += " пробы";
                    object before = change.Before == null ? null : FieldValue(change.Before, field);
                    object after = change.After == null ? null : FieldValue(change.After, field);
                    if (!Equals(before, after) || (prefix != "" && field == "Name"))
                        yield return new[] { time, label, prefix + title, FormatValue(before), FormatValue(after), entry.Reason };
                }
            }
        }
    }

    private void ShowHistory()
    {
        var ids = new HashSet<int>(SelectedIds());
        var choice = ids.Count == 0 ? DialogResult.No : MessageBox.Show(this,
            "Показать историю только выделенных строк (" + ids.Count + ")?\n«Нет» откроет весь журнал.",
            "Журнал изменений", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (choice == DialogResult.Cancel) return;
        ShowHistory(choice == DialogResult.Yes ? ids : null);
    }

    private void ShowHistory(HashSet<int> selected)
    {
        using (var dialog = new Form { Text = "Журнал изменений · " + Path.GetFileName(path),
            StartPosition = FormStartPosition.CenterParent, Width = Math.Min(1040, Screen.PrimaryScreen.WorkingArea.Width),
            Height = Math.Min(560, Screen.PrimaryScreen.WorkingArea.Height), MinimumSize = new Size(540, 300) })
        {
            var history = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, RowHeadersVisible = false,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, BackgroundColor = SystemColors.Window,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
            foreach (string name in new[] { "Дата и время", "Строка", "Действие / поле", "Было", "Стало", "Причина" })
                history.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, MinimumWidth = 82,
                    SortMode = DataGridViewColumnSortMode.NotSortable });
            history.Columns[0].MinimumWidth = 138;
            history.Columns[5].FillWeight = 190;
            var more = new Button { Dock = DockStyle.Bottom, Text = "Показать ещё", Height = 32 };
            dialog.Controls.Add(history);
            dialog.Controls.Add(more);
            using (var rows = HistoryRows(selected).GetEnumerator())
            {
                Action load = delegate
                {
                    for (int i = 0; i < 250; i++)
                    {
                        if (!rows.MoveNext()) { more.Visible = false; break; }
                        history.Rows.Add(rows.Current);
                    }
                };
                more.Click += delegate { Run(load); };
                load();
                if (history.Rows.Count == 0) { MessageBox.Show(this, "В журнале ещё нет записей."); return; }
                dialog.ShowDialog(this);
            }
        }
    }
}
