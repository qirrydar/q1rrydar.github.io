using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private void ChooseDatabaseReader(string selected, bool follow)
    {
        if (!String.Equals(Path.GetFileName(selected), "FreeMeasures.DB", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Для дежурной таблицы выберите FreeMeasures.DB.");
        var header = ParadoxCopy.Inspect(selected);
        bool driver = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IDAPI32.DLL"));
        using (var dialog = new Form { Text = "КВАНТ-2А · Дежурная таблица", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(570, 340), MaximizeBox = false, MinimizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog })
        {
            var name = new TextBox { Left = 16, Top = 14, Width = 538, ReadOnly = true, Text = selected };
            var title = new Label { Left = 16, Top = 50, Width = 538, Height = 26, ForeColor = Color.FromArgb(25, 68, 109),
                Text = "Paradox   ·   FreeMeasures.DB   ·   Записей по заголовку — " + header.Count +
                    (header.Protected ? "   ·   Защищена" : "   ·   Без защиты") };
            var note = new Label { Left = 16, Top = 80, Width = 538, Height = 74, Text = header.Protected ?
                "Для прямого чтения нужен пароль таблицы в BDE. Без него откройте в КВАНТ «Журналы» → «Дежурная таблица» → «Выборка», задайте период и нажмите Excel. По умолчанию видны последние 50 образцов. Проверьте активный лист перед загрузкой." :
                "Для разового чтения выберите закрытую копию. Индекс и драйвер не требуются. Кодировка по заголовку — " +
                header.CodePage + ". Для русской базы проверьте кириллицу в предварительном просмотре." };
            var direct = new Button { Left = 16, Top = 159, Width = 260, Height = 34, Text = "Прочитать копию .DB",
                DialogResult = DialogResult.OK, Enabled = !header.Protected };
            var codePage = new ComboBox { Left = 290, Top = 165, Width = 264, DropDownStyle = ComboBoxStyle.DropDownList,
                Enabled = !header.Protected };
            codePage.Items.AddRange(new[] { "Windows-1251 · русский", "Windows-1252 · западный" });
            codePage.SelectedIndex = 0;
            var excel = new Button { Left = 16, Top = 159, Width = 260, Height = 34, Text = "Прочитать активный лист Excel",
                DialogResult = DialogResult.Yes };
            var exported = new Button { Left = 290, Top = 159, Width = 264, Height = 34, Text = "Сверить файл выгрузки…",
                DialogResult = DialogResult.Retry };
            var bde = new Button { Left = 16, Top = 209, Width = 260, Height = 34,
                Text = follow ? "BDE · подключить с обновлением" : "BDE · прочитать один раз",
                DialogResult = DialogResult.Ignore, Enabled = driver };
            var hint = new Label { Left = 290, Top = 209, Width = 264, Height = 58, Text = driver ?
                "BDE открывает таблицу на чтение. Совпадающие ID обновятся в зеркале." :
                "Для BDE запустите зеркало рядом с IDAPI32.DLL из комплекта КВАНТ." };
            var cancel = new Button { Left = 444, Top = 290, Width = 110, Height = 32, Text = "Отмена", DialogResult = DialogResult.Cancel };
            dialog.Controls.AddRange(new Control[] { name, title, note, bde, hint, cancel });
            if (header.Protected)
            {
                direct.Dispose();
                codePage.Dispose();
                dialog.Controls.AddRange(new Control[] { excel, exported });
            }
            else
            {
                excel.Dispose();
                exported.Dispose();
                dialog.Controls.AddRange(new Control[] { direct, codePage });
            }
            dialog.CancelButton = cancel;
            switch (dialog.ShowDialog(this))
            {
                case DialogResult.OK:
                    ReadDatabaseCopy(selected, codePage.SelectedIndex == 1 ? 1252 : 1251);
                    break;
                case DialogResult.Ignore:
                    ImportDatabase(selected, follow, AskPassword);
                    break;
                case DialogResult.Yes:
                    PreviewExport(ExcelSelection.Active(true), "Активный лист Excel", null, null, header.Count);
                    break;
                case DialogResult.Retry:
                    using (var picker = new OpenFileDialog { Filter = "Выгрузка КВАНТ|*.xlsx;*.csv;*.tsv;*.txt", RestoreDirectory = true })
                    {
                        if (picker.ShowDialog(this) != DialogResult.OK) return;
                        var bytes = ExportTable.Snapshot(picker.FileName);
                        var sheet = ExportTable.Open(picker.FileName, bytes, null, names => ImportPreview.ChooseSheet(this, names));
                        if (sheet != null) PreviewExport(sheet, Path.GetFileName(picker.FileName), null, null, header.Count);
                    }
                    break;
            }
        }
    }

    private void ReadDatabaseCopy(string selected, int codePage)
    {
        var records = ParadoxCopy.Read(selected, codePage);
        if (records.Count == 0) throw new InvalidDataException("В этой копии нет измерений.");
        string examples = String.Join(Environment.NewLine, records.Take(3).Select(r =>
            "ID " + r.Id + "  ·  " + FormatValue(r.Timestamp) + "  ·  " + r.Name + "  ·  " + r.Element +
            "  ·  " + FormatValue(r.Get("Conc")) + " " + FormatValue(r.Get("Razm"))));
        string report = ImportPreview.Compare(file, records, MirrorSource.Fields, true);
        if (MessageBox.Show(this, report + "\n\nПервые записи · Windows-" + codePage + "\n" + examples +
            "\n\nПроверьте кириллицу и единицы. Загрузить в текущую таблицу?", "Чтение копии FreeMeasures.DB",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        SetSource(null);
        ApplyExport(records, MirrorSource.Fields, "FreeMeasures.DB · Копия");
        SetView(true);
    }
}
