using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private Measurement ActiveRecord()
    {
        var row = SelectedRecord();
        if (row == null) throw new InvalidOperationException("Сначала выберите строку дежурной таблицы.");
        return row;
    }

    private static Form JournalDialog(string title, int width, int height)
    {
        return new Form { Text = title, ClientSize = new Size(width, height), StartPosition = FormStartPosition.CenterParent,
            Font = new Font("Tahoma", 10f), MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog };
    }

    private static Button DialogButton(Form form, string name, int left, int width, DialogResult response)
    {
        var b = Classic(name);
        b.SetBounds(left, form.ClientSize.Height - 47, width, 33);
        b.DialogResult = response;
        form.Controls.Add(b);
        if (response == DialogResult.OK) form.AcceptButton = b;
        if (response == DialogResult.Cancel) form.CancelButton = b;
        return b;
    }

    private void ApplyAnalysis(Func<Measurement,Measurement> operation, string reason)
    {
        RequireLocal();
        var ids = SelectedIds();
        if (ids.Length == 0) throw new InvalidOperationException("Выберите строки.");
        file.Session.Transform(ids, operation, reason);
        SetView(false);
    }

    private void DefineBlank()
    {
        RequireLocal();
        bool remove = ActiveRecord().Get("IsBlank") != null;
        string action = remove ? "Снять отметку холостого образца" : "Назначить холостым образцом";
        if (MessageBox.Show(this, action + " для выбранных строк (" + SelectedIds().Length + ")?\n" +
            "Прикреплённые ранее значения не изменятся.", "Холостые образцы", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) != DialogResult.Yes) return;
        ApplyAnalysis(r => {
            if (!remove && (r.Get("Conc") == null || r.Get("BlankConc") != null || String.IsNullOrWhiteSpace(r.Element)))
                throw new InvalidOperationException("Нужны элемент и концентрация. Сначала отключите прежнюю поправку.");
            return r.WithValue("IsBlank", remove ? null : (object)true);
        }, action);
    }

    private static bool Compatible(Measurement row, Measurement blank)
    {
        return row.Id != blank.Id && row.Get("IsBlank") == null && blank.Get("IsBlank") != null &&
            blank.Get("Conc") is double && !String.IsNullOrWhiteSpace(row.Element) &&
            String.Equals(row.Element, blank.Element, StringComparison.OrdinalIgnoreCase) &&
            !String.IsNullOrWhiteSpace((string)row.Get("Razm")) &&
            String.Equals((string)row.Get("Razm"), (string)blank.Get("Razm"), StringComparison.OrdinalIgnoreCase);
    }

    private static Measurement AttachValue(Measurement row, Measurement blank)
    {
        if (!Compatible(row, blank)) throw new InvalidOperationException("Элемент и размерность образца и холостого должны совпасть.");
        return JournalMath.Prepare(JournalMath.RememberSample(row).WithValue("BlankName", blank.Name + " (№ " + blank.Id + ")")
            .WithValue("BlankConc", blank.Get("Conc")));
    }

    private void AttachBlank() { RequireLocal(); BlanksDialog(true); }
    private void ListBlanks() { BlanksDialog(false); }

    private void BlanksDialog(bool attach)
    {
        var current = ActiveRecord();
        var all = viewingSource ? file.SourceRows.Values.AsEnumerable() : file.Session.View().AsEnumerable();
        var rows = all.Where(r => r.Get("IsBlank") != null && (!attach || Compatible(current,r))).ToArray();
        using (var dialog = JournalDialog("Холостые образцы", 590, 315))
        {
            var list = new ListBox { Left = 12, Top = 64, Width = 564, Height = 190, HorizontalScrollbar = true };
            foreach (var b in rows)
                list.Items.Add(String.Format("№ {0}    {1}    {2}    {3}    {4} {5}", b.Id, DisplayValue(b,"DT"), b.Name,
                    b.Element, FormatValue(b.Get("Conc")), b.Get("Razm")));
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            dialog.Controls.Add(list);
            dialog.Controls.Add(new Label { Left = 12, Top = 12, Width = 564, Height = 50,
                Text = attach ? rows.Length > 0 ?
                    "Значение фиксируется при прикреплении. Поправка будет вычтена при расчёте «С в пробе» для выбранных строк." :
                    "Нет подходящих холостых. Задайте одинаковые элемент и размерность и отметьте холостую строку через «Определить»." :
                    current.Get("BlankConc") == null ? "К текущей строке холостой образец не прикреплён." :
                    "Прикреплён " + current.Get("BlankName") + " · " + FormatValue(current.Get("BlankConc")) });
            if (attach) DialogButton(dialog, "Прикрепить", 295, 139, DialogResult.OK).Enabled = rows.Length > 0;
            else DialogButton(dialog, "Отключить поправку", 231, 205, DialogResult.Yes).Enabled =
                !viewingSource && SelectedIds().Any(i => file.Session.GetRow(i).Get("BlankConc") != null);
            DialogButton(dialog, "Закрыть", 450, 126, DialogResult.Cancel);
            var result = dialog.ShowDialog(this);
            if (result == DialogResult.OK && list.SelectedIndex >= 0)
                ApplyAnalysis(r => AttachValue(r, rows[list.SelectedIndex]), "Учёт холостого образца");
            if (result == DialogResult.Yes)
                ApplyAnalysis(r => JournalMath.Prepare(r.WithValue("BlankName", null).WithValue("BlankConc", null)), "Отключение холостого образца");
        }
    }

    private void PrepareSample()
    {
        RequireLocal();
        var row = ActiveRecord();
        using (var form = JournalDialog("Пробоподготовка · выбрано строк " + SelectedIds().Length, 490, 255))
        {
            var boxes = new TextBox[3];
            var unit = new ComboBox { Left = 387, Top = 16, Width = 76, DropDownStyle = ComboBoxStyle.DropDownList };
            unit.Items.AddRange(new[] { "мл", "г" });
            unit.SelectedIndex = (string)row.Get("AmountUnit") == "г" ? 1 : 0;
            form.Controls.Add(unit);
            for (int i = 0; i < 3; i++)
            {
                form.Controls.Add(new Label { Left = 15, Top = 20 + 36 * i, Width = 212, Text = i == 0 ? "Количество пробы" : factorLabels[i].Text });
                boxes[i] = new TextBox { Left = 229, Top = 16 + 36 * i, Width = 146, Text = factors[i].Text };
                form.Controls.Add(boxes[i]);
            }
            var preview = new Label { Left = 16, Top = 124, Width = 464, Height = 78 };
            form.Controls.Add(preview);
            var ok = DialogButton(form, "Применить", 195, 141, DialogResult.OK);
            DialogButton(form, "Отключить", 15, 137, DialogResult.No);
            DialogButton(form, "Отмена", 350, 125, DialogResult.Cancel);
            Func<Measurement,Measurement> calculate = r => JournalMath.Prepare(JournalMath.RememberSample(r)
                .WithValue("Amount",JournalMath.Number(boxes[0].Text)).WithValue("AmountUnit",unit.Text)
                .WithValue("Volume",JournalMath.Number(boxes[1].Text)).WithValue("Dilution",JournalMath.Number(boxes[2].Text)));
            EventHandler update = delegate {
                try
                {
                    var value = calculate(row);
                    preview.Text = "(С в образце − С холостого) × объём / количество × К\n" +
                        "Текущая строка    " + FormatValue(value.Get("ProbaConc")) + " " + value.Get("ProbaRazm");
                    ok.Enabled = true;
                }
                catch (Exception ex) { preview.Text = ex.Message; ok.Enabled = false; }
            };
            foreach (var b in boxes) b.TextChanged += update;
            unit.SelectedIndexChanged += update;
            update(null, EventArgs.Empty);
            var result = form.ShowDialog(this);
            if (result == DialogResult.OK) ApplyAnalysis(calculate, "Изменение пробоподготовки");
            if (result == DialogResult.No) ApplyAnalysis(r => JournalMath.Prepare(r.WithValue("Amount",null).WithValue("Volume",null)
                .WithValue("Dilution",null).WithValue("AmountUnit",null)), "Отключение пробоподготовки");
        }
    }

    private static readonly string[] SummaryFields = { "Conc", "SKO", "RSKO" };

    private static bool DiffersAtFourPlaces(Measurement source, Measurement computed)
    {
        return source != null && SummaryFields.Any(field => source.Get(field) != null &&
            (computed.Get(field) == null || Math.Round((double)source.Get(field),4) != Math.Round((double)computed.Get(field),4)));
    }

    private void CompareSeries()
    {
        var row = ActiveRecord();
        Measurement original;
        file.SourceRows.TryGetValue(row.Id, out original);
        var local = file.Session.GetRow(row.Id);
        var values = JournalMath.Decode((string)row.Get("Replicates"));
        if (values.Length == 0) throw new InvalidOperationException("В выбранной строке нет серии. Откройте «Мои правки» и введите концентрации.");
        var calculated = JournalMath.Summary(row,values);
        using (var dialog = JournalDialog("Сверка серии · " + row.Name, 660, 268))
        {
            string[] labels = { "Показатель", "С в образце", "СКО", "ОСКО, %" };
            string[] titles = { "Источник", "Мои правки", "По серии" };
            var records = new[] {original,local,calculated};
            for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
            {
                string text = i == 0 ? labels[j] : j == 0 ? titles[i-1] : records[i-1] == null ? "" :
                    FormatValue(records[i-1].Get(SummaryFields[j-1]));
                var box = new TextBox { ReadOnly = true, Text = text.Length == 0 ? "—" : text, TabStop = i*j != 0,
                    Left = 10 + j*160, Top = 12 + i*31, Width = 158, BackColor = i*j == 0 ? SystemColors.Control : SystemColors.Window };
                dialog.Controls.Add(box);
            }
            dialog.Controls.Add(new Label {Left = 12, Top = 142, Width = 636, Height = 68,
                Text = "Определений — " + values.Length + ". СКО по n − 1. ОСКО от модуля среднего.\n" +
                    (original == null ? "Локальная строка без источника." : DiffersAtFourPlaces(original, calculated) ?
                    "Есть отличие от источника при округлении до 4 знаков. Проверьте точность исходной серии." :
                    "По заполненным полям источника расхождений до 4 знаков не найдено.") });
            DialogButton(dialog, "Закрыть", 510, 138, DialogResult.Cancel);
            dialog.ShowDialog(this);
        }
    }

    private void Quality()
    {
        using (var dialog = JournalDialog("Контроль качества · выборка", 600, 412))
        {
            var input = new TextBox { Left = 240, Top = 16, Width = 104 };
            var list = new ListBox { Left = 12, Top = 90, Width = 574, Height = 236, HorizontalScrollbar = true };
            var summary = new Label { Left = 12, Top = 330, Width = 570, Height = 30 };
            dialog.Controls.AddRange(new Control[] {
                new Label { Text = "Допустимое ОСКО, %", Left = 12, Top = 19, Width = 220 }, input,
                new Label { Text = "Укажите предел из вашей методики. Пустое поле оставляет только проверку серии.", Left = 12, Top = 49, Width = 576, Height = 40 }, list, summary });
            var indices = new List<int>();
            Action check = delegate {
                list.Items.Clear();
                indices.Clear();
                double? limit = (double?)MirrorSource.ParseNumber(input.Text);
                if (limit < 0) throw new FormatException("Предел должен быть неотрицательным.");
                int checks = 0;
                foreach (DataGridViewRow line in grid.Rows)
                {
                    var row = (Measurement)line.Tag;
                    var values = JournalMath.Decode((string)row.Get("Replicates"));
                    double? relative = (double?)row.Get("RSKO");
                    var issues = new List<string>();
                    if (values.Length < 2) issues.Add("нет полной серии");
                    else
                    {
                        Measurement original;
                        if (file.SourceRows.TryGetValue(row.Id,out original) &&
                            DiffersAtFourPlaces(original,JournalMath.Summary(row,values))) issues.Add("расхождение с источником");
                    }
                    if (row.Get("ManualResult") != null) issues.Add("ручная правка");
                    if (!relative.HasValue) issues.Add("нет ОСКО");
                    else if (relative < 0 || (double?)row.Get("SKO") < 0) issues.Add("отрицательное отклонение");
                    else if (limit.HasValue && relative > limit) issues.Add("ОСКО выше предела");
                    if (issues.Count > 0) checks++;
                    indices.Add(line.Index);
                    list.Items.Add(String.Format("{0}. {1}   {2}   {3}   ОСКО {4}   {5}", line.Index+1, DisplayValue(row,"DT"),row.Name,
                        row.Element, FormatValue(relative), String.Join(", ", issues)));
                }
                summary.Text = "Строк " + indices.Count + "    Требуют проверки " + checks;
            };
            var button = Classic("Проверить");
            button.SetBounds(366, 13, 135, 32);
            button.Click += delegate { Run(check); };
            dialog.Controls.Add(button);
            dialog.AcceptButton = button;
            DialogButton(dialog,"К строке",302,132,DialogResult.OK);
            DialogButton(dialog,"Закрыть",450,132,DialogResult.Cancel);
            list.DoubleClick += delegate { dialog.DialogResult = DialogResult.OK; };
            check();
            if (dialog.ShowDialog(this) == DialogResult.OK && list.SelectedIndex >= 0)
                grid.CurrentCell = grid.Rows[indices[list.SelectedIndex]].Cells[FirstJournalColumn];
        }
    }
}
