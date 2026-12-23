#if CHECK
using System;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Kvant.Editor;

internal sealed partial class DemoWindow
{
    private const string ExcelNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

    private static PackagePart MakePart(Package package, string path, string kind, string xml)
    {
        var part = package.CreatePart(new Uri("/xl/" + path, UriKind.Relative),
            "application/vnd.openxmlformats-officedocument.spreadsheetml." + kind + "+xml");
        using (var stream = part.GetStream(FileMode.Create, FileAccess.Write))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(xml);
        return part;
    }

    private static byte[] Workbook(string value, string header, string sample, bool epoch)
    {
        using (var buffer = new MemoryStream())
        {
            using (var package = Package.Open(buffer, FileMode.Create, FileAccess.ReadWrite))
            {
                var main = MakePart(package, "workbook.xml", "sheet.main",
                    "<workbook xmlns='" + ExcelNamespace + "' xmlns:r='" + Relations.TrimEnd('/') + "'>" +
                    "<workbookPr date1904='" + (epoch ? "1" : "0") + "'/><sheets>" +
                    "<sheet name='Титул' sheetId='1' r:id='one'/><sheet name='Дежурная' sheetId='2' r:id='two'/>" +
                    "</sheets></workbook>");
                package.CreateRelationship(main.Uri, TargetMode.Internal, Relations + "officeDocument");
                var ss = MakePart(package, "sharedStrings.xml", "sharedStrings",
                    "<sst xmlns='" + ExcelNamespace + "'><si><t>ID</t></si><si><t>Дата</t></si><si><t>Время</t></si>" +
                    "<si><t>Название</t></si><si><t>Элемент</t></si><si><t>" + header + "</t></si><si><t>СКО</t></si>" +
                    "<si><r><t>Проба</t></r><r><t>" + sample + "</t></r></si></sst>");
                main.CreateRelationship(ss.Uri, TargetMode.Internal, Relations + "sharedStrings");
                var title = MakePart(package, "worksheets/first.xml", "worksheet",
                    "<worksheet xmlns='" + ExcelNamespace + "'><sheetData/></worksheet>");
                main.CreateRelationship(title.Uri, TargetMode.Internal, Relations + "worksheet", "one");
                var data = MakePart(package, "worksheets/data.xml", "worksheet",
                    "<worksheet xmlns='" + ExcelNamespace + "'><sheetData>" +
                    "<row r='1'><c r='A1' t='inlineStr'><is><t>Учебная выгрузка</t></is></c></row>" +
                    "<row r='4'>" + String.Concat(Enumerable.Range(0, 7).Select(i =>
                        "<c r='" + (char)('A' + i) + "4' t='s'><v>" + i + "</v></c>")) + "</row>" +
                    "<row r='6'><c r='A6'><v>502</v></c><c r='B6'><v>" + (epoch ? "43830" : "45292") + "</v></c>" +
                    "<c r='C6'><v>0.5</v></c><c r='D6' t='s'><v>7</v></c><c r='E6' t='inlineStr'><is><t>Fe</t></is></c>" +
                    "<c r='F6'>" + value + "</c></row></sheetData></worksheet>");
                main.CreateRelationship(data.Uri, TargetMode.Internal, Relations + "worksheet", "two");
            }
            return buffer.ToArray();
        }
    }

    private static void Require(bool ok, string step)
    {
        if (!ok) throw new Exception("Mirror check: " + step);
    }

    private void CheckJournalImport()
    {
        const string header = "Дата;Время;Название;Элемент;С в образце;Размерность;СКО;ОСКО, %;С в пробе;Размерность";
        const string values = "19.01.2026;16:52:32;Учебная;Fe;2;мг/л;0;0;4;мкг/л";
        const string extra = ";Метод;Методика;Калибровка;Параллельные определения";
        const string details = ";Абсорбция;ГОСТ;К1;\"1,5;2.5\"";
        string legacy = header + "\r\n" + values;
        string extended = header + extra + "\r\n" + values + details;
        string target = path + ".journal.kvantdemo";
        try
        {
            var data = DemoTableFile.Create(target, new Measurement[0]);
            MirrorSource.Import(data, legacy);
            data.Save();
            data = DemoTableFile.Open(target);
            using (var preview = new ImportPreview(ExportTable.FromText(extended), "Проверка", false, data))
            {
                preview.ValidateRows();
                Require(preview.Comparison(data).Contains("Новых — 0") &&
                    MirrorSource.Synchronize(data, preview.Records, preview.Supplied) == 1, "upgrade old anonymous import");
            }
            var rich = data.Session.View().Single();
            Require((string)rich.Get("Method") == "Абсорбция" && (string)rich.Get("Procedure") == "ГОСТ" &&
                (string)rich.Get("Calibration") == "К1" && (string)rich.Get("Replicates") == "1.5;2.5" &&
                (string)rich.Get("Razm") == "мг/л" && (string)rich.Get("ProbaRazm") == "мкг/л" &&
                (double)rich.Get("SKO") == 0 && MirrorSource.Import(data, legacy) == 0, "preserve optional journal columns");
            string withId = "ID;" + header + extra + "\r\n77;" + values + details;
            MirrorSource.Import(data, withId);
            int id = data.SourceRows.Values.Single(r => ExternalId(r) == "77").Id;
            data.Session.Transform(new[] { id }, r => JournalMath.Series(r, new[] {2d, 2d}), "Локальная серия");
            MirrorSource.Import(data, withId.Replace("Fe;2;", "Fe;3;").Replace("1,5;2.5", "3;3"));
            data.Save();
            data = DemoTableFile.Open(target);
            var edited = data.Session.View().Single(r => r.Id == id);
            Require((double)data.SourceRows[id].Get("Conc") == 3 && (double)edited.Get("Conc") == 2 &&
                (string)edited.Get("Replicates") == "2;2", "preserve local series and matching old mean");
            bool rejected = false;
            try { MirrorSource.Import(data, withId.Replace("1,5;2.5", "1;;2")); }
            catch (FormatException) { rejected = true; }
            Require(rejected && !data.SourceChanged, "reject malformed series");
            const string raw = "ID;Дата;Название;Элемент;С в образце;Размерность;Параллельные определения\r\n" +
                "78;19.01.2026;Учебная;Fe;;мг/л;\"1;2;3\"";
            MirrorSource.Import(data, raw);
            var sample = data.Session.View().Single(r => ExternalId(r) == "78");
            Require(Math.Abs((double)sample.Get("Conc") - 2) < 1e-12 &&
                Math.Abs((double)sample.Get("SKO") - 1) < 1e-12 &&
                Math.Abs((double)sample.Get("RSKO") - 50) < 1e-12, "derive missing series summaries");
            data.Session.Transform(new[] { sample.Id }, r => JournalMath.Prepare(JournalMath.RememberSample(r)
                .WithValue("BlankConc", 1d).WithValue("Amount", 1d).WithValue("Volume", 2d)), "Холостая проба");
            foreach (string invalid in new[] { raw.Replace(";Fe;", ";Cu;"), raw.Replace("мг/л", "мкг/л") })
            {
                rejected = false;
                try { MirrorSource.Import(data, invalid); }
                catch (FormatException) { rejected = true; }
                Require(rejected, "reject incompatible blank");
            }
            MirrorSource.Import(data, raw.Replace("1;2;3", "2;4;6"));
            sample = data.Session.View().Single(r => ExternalId(r) == "78");
            Require(Math.Abs((double)sample.Get("ProbaConc") - 6) < 1e-12 &&
                Math.Abs((double)sample.Get("SKO") - 2) < 1e-12, "refresh preparation and series on reimport");
        }
        finally
        {
            foreach (var name in new[] { target, target + ".bak", target + ".lock" })
                if (File.Exists(name)) File.Delete(name);
        }
    }

    private void CheckAnonymousUpdates()
    {
        const string header = "Дата;Время;Название;Элемент;С в образце;Размерность;СКО;ОСКО, %\r\n";
        const string prefix = "01.01.2026;9:11:47;A;Cu;";
        const string a = prefix + "1;мг/л;0,2;20\r\n";
        const string b = prefix + "2;мг/л;0,2;10\r\n";
        const string c = prefix + "3;мг/л;0,3;10\r\n";
        const string d = prefix + "4;мг/л;0,4;10\r\n";
        string target = path + ".match.kvantdemo";
        try
        {
            var data = DemoTableFile.Create(target,new Measurement[0]);
            MirrorSource.Import(data,header + a + b);
            var key = data.SourceRows[1].Get(MirrorSource.SourceKey);
            data.Session.Edit(new[] {1},"Name","Локально","Проверка");
            data.Session.Edit(new[] {1},"Conc",9d,"Проверка");
            data.Save();
            data = DemoTableFile.Open(target);
            string[] fields;
            var rows = MirrorSource.Parse(header + b + c,out fields);
            var preview = ImportPreview.Compare(data,rows,fields,false);
            Require(preview.Contains("Новых — 0, с изменениями — 1") && preview.Contains("Конфликтов в ячейках — 1") &&
                !data.SourceChanged, "anonymous preview");
            Require(MirrorSource.Synchronize(data,rows,fields) == 1, "anonymous correction");
            data.Save();
            data = DemoTableFile.Open(target);
            Require(data.SourceRows.Count == 2 && Equals(data.SourceRows[1].Get(MirrorSource.SourceKey),key) &&
                Equals(data.SourceRows[1].Get("Conc"),3d) && Equals(data.SourceRows[2].Get("Conc"),2d) &&
                data.Session.GetRow(1).Name == "Локально" && Equals(data.Session.GetRow(1).Get("Conc"),9d) &&
                MirrorSource.Import(data,header + c + b) == 0, "stable link after reorder and reload");
            var uncertain = MirrorSource.Parse(header + a + d,out fields);
            bool blocked = false;
            try { MirrorSource.Synchronize(data,uncertain,fields); } catch (FormatException) { blocked = true; }
            Require(blocked && !data.SourceChanged, "ambiguous automatic update is atomic");
            var match = ImportMatch.Create(data,uncertain,(row,choices) => choices.Last());
            Require(ImportPreview.Compare(data,uncertain,fields,false,match).Contains("Новых — 0") &&
                MirrorSource.Synchronize(data,uncertain,fields,match) == 2 && Equals(data.SourceRows[2].Get("Conc"),1d),
                "manual matching used once per candidate");
            Require(MirrorSource.Import(data,header + a + d + b) == 1 && data.SourceRows.Count == 3 &&
                MirrorSource.Import(data,header + b + d + a) == 0, "new row reuses an obsolete signature safely");
            data.Session.Delete(new[] {1},"Проверка удаления");
            Require(MirrorSource.Import(data,header + b + c + a) == 1 && data.Session.View().Count == 2 &&
                Equals(data.SourceRows[1].Get("Conc"),3d), "source update respects local deletion");
            var renamed = MirrorSource.Parse(header + b + c + a.Replace(";A;",";B;"),out fields);
            match = ImportMatch.Create(data,renamed,(row,choices) => choices.Single(),true);
            Require(MirrorSource.Synchronize(data,renamed,fields,match) == 1 && data.SourceRows[2].Name == "B" &&
                data.SourceRows.Count == 3, "confirm changed identity");
            Require(MirrorSource.Import(data,header + c + c + b + a.Replace(";A;",";B;")) == 1 &&
                MirrorSource.Import(data,header + c + c + b + a.Replace(";A;",";B;")) == 0, "preserve real repeats");
            Console.WriteLine("Passed anonymous corrections, reorder, ambiguity, deletions and repeated import.");
        }
        finally
        {
            foreach (var name in new[] { target, target + ".bak", target + ".lock" })
                if (File.Exists(name)) File.Delete(name);
        }
    }

    private void CheckExcel()
    {
        CheckJournalImport();
        CheckAnonymousUpdates();
        string source = path + ".xlsx";
        int before = file.SourceRows.Count;
        try
        {
            string samplePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SAMPLE.csv");
            if (File.Exists(samplePath))
            {
                string seriesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SAMPLE-SERIES.csv");
                var demo = ExportTable.Open(samplePath, ExportTable.Snapshot(samplePath), null, null);
                string[] mapped;
                var examples = new ExportMap(demo, 0).Parse(demo, out mapped);
                if (File.Exists(seriesPath))
                {
                    var records = examples.Select((r,index) => new Measurement(index+1,r.CopyFields())).ToArray();
                    var groups = ReadSeriesReport(ExportTable.Open(seriesPath,ExportTable.Snapshot(seriesPath),null,null),records);
                    Require(groups.Count == 2 && groups[2].SequenceEqual(new[]{3.7,3.75,3.8}), "packaged report");
                }
                Require(examples.Count == 2 && ExternalId(examples[0]) == "900001" &&
                    (double)examples[0].Get("RSKO") == 2.5 &&
                    JournalMath.Decode((string)examples[0].Get("Replicates")).Length == 3, "packaged sample");
            }
            var cells = (object[,])Array.CreateInstance(typeof(object), new[] { 2, 5 }, new[] { 1, 1 });
            object[] labels = { "ID", "Дата", "Название", "Элемент", "В образце" };
            object[] row = { 771.0, 45292.5, "Кириллица", "Pb", 1.2345678901234567 };
            for (int i = 0; i < labels.Length; i++) { cells[1, i + 1] = labels[i]; cells[2, i + 1] = row[i]; }
            var selection = new { Areas = new { Count = 1 }, Rows = new { Count = 2 }, Columns = new { Count = 5 },
                HasFormula = false, Row = 4, Value2 = cells,
                Worksheet = new { Name = "Лист", Parent = new { Name = "Учебная.xls", Date1904 = false } } };
            var selected = new ExcelSelection().Read(new { Selection = selection });
            var entire = new ExcelSelection().Read(new { ActiveSheet = new { UsedRange = selection } }, true);
            using (var preview = new ImportPreview(entire, "Активный лист", false, file))
            {
                preview.DatabaseCount = 249;
                preview.ValidateRows();
                Require(preview.Comparison(file).Contains("Количество отличается") && preview.Records.Count == 1, "partial worksheet");
                preview.DatabaseCount = 1;
                Require(preview.Comparison(file).Contains("Количество совпало"), "worksheet count");
            }
            string[] columns;
            var checkedRow = new ExportMap(selected, 0).Parse(selected, out columns).Single();
            Require(checkedRow.Timestamp == new DateTime(2024, 1, 1, 12, 0, 0) && checkedRow.Name == "Кириллица"
                && (double)checkedRow.Get("Conc") == (double)row[4] && ExternalId(checkedRow) == "771", "Excel selection");
            const string actualHeader = "Дата;Время;Название;Элемент;С в образце;Размерность;ОСКО, %;СКО абс.;С в пробе;Размерность\r\n";
            const string actualRow = "19.01.2026;16:52:32;Учебная;Fe;0,125;мг/л;1,25;0,01;2,5;мкг/л\r\n";
            var kvant = ExportTable.FromText(actualHeader + actualRow);
            var recordK = new ExportMap(kvant, 0).Parse(kvant, out columns).Single();
            Require(KvantBridge.Stable(kvant, ExportTable.FromText(actualHeader + actualRow)) &&
                !KvantBridge.Stable(kvant, ExportTable.FromText(actualHeader + actualRow + actualRow)) &&
                !KvantBridge.Stable(kvant, ExportTable.FromText(actualHeader + actualRow.Replace("1,25", "0,25"))) &&
                !KvantBridge.Matches(entire) && recordK.Timestamp == new DateTime(2026,1,19,16,52,32) &&
                (string)recordK.Get("Razm") == "мг/л" && (string)recordK.Get("ProbaRazm") == "мкг/л" &&
                (double)recordK.Get("SKO") == 0.01 && (double)recordK.Get("RSKO") == 1.25, "Kvant 2.9.4 Excel");
            var single = ExportTable.FromText("12.12.2026 09:30\tУчебная проба\tCu\t2,125");
            using (var preview = new ImportPreview(single, "Буфер", false))
            {
                Require(preview.Map.Header == -1, "headerless selection");
                Array.Copy(new[] { "DT", "Name", "Element", "Conc" }, preview.Map.Fields, 4);
                preview.ValidateRows();
                Require((double)preview.Records.Single().Get("Conc") == 2.125, "first row included");
            }
            var bytes = Workbook("<v>1.2345678901234567</v>", "Результат", "А", false);
            File.WriteAllBytes(source, bytes);
            var sheet = ExportTable.Open(source, bytes, null, names => names.Single(n => n == "Дежурная"));
            using (var preview = new ImportPreview(sheet, "Учебная выгрузка", true))
            {
                preview.Show(this);
                Require(preview.Map.Header == 1 && preview.Map.Fields[5] == "", "title and unknown field");
                var grid = preview.Controls.OfType<DataGridView>().Single();
                grid.Rows[5].Cells[1].Value = "В образце *";
                preview.ValidateRows();
                var record = preview.Records.Single();
                Require(record.Timestamp == new DateTime(2024, 1, 1, 12, 0, 0) && record.Name == "ПробаА" &&
                    record.Element == "Fe" && record.Get("SKO") == null &&
                    (double)record.Get("Conc") == 1.2345678901234567, "preview cells");
                AcceptExport(preview, "Учебная выгрузка", source, bytes);
            }
            Require(viewingSource && file.SourceRows.Count == before + 1, "initial load");
            int id = file.SourceRows.Values.Single(r => (string)r.Get(MirrorSource.SourceKey) == "id:502").Id;
            SetView(false);
            file.Session.Edit(new[] { id }, "Name", "Локально", "Тест импорта");
            File.WriteAllBytes(source, Workbook("<v>2.25</v>", "Результат", "Б", false));
            PollSource();
            Require(sourcePaused && file.SourceRows[id].Name == "ПробаА", "pause");
            Save();
            PollSource();
            PollSource();
            file = DemoTableFile.Open(path);
            savedCount = 0;
            var local = file.Session.View().Single(r => r.Id == id);
            Require(file.SourceRows.Count == before + 1 && file.SourceRows[id].Name == "ПробаБ" &&
                local.Name == "Локально" && (double)local.Get("Conc") == 2.25, "merge and save");
            foreach (var bad in new[] { Workbook("<f>2+3</f><v>5</v>", "Результат", "В", false),
                Workbook("<v>3</v>", "Иное поле", "В", false), new byte[] { 1, 2, 3 } })
            {
                File.WriteAllBytes(source, bad);
                PollSource();
                PollSource();
                Require(sourceStatus.Text.StartsWith("Ошибка импорта") && file.SourceRows[id].Name == "ПробаБ" &&
                    !IsDirty, "reject invalid input");
            }
            string[] supplied;
            var oldEpoch = ExcelExport.Read(Workbook("<v>0</v>", "Conc", "Г", true), "Дежурная", null);
            Require(new ExportMap(oldEpoch, 1).Parse(oldEpoch, out supplied).Single().Timestamp ==
                new DateTime(2024, 1, 1, 12, 0, 0), "1904 system");
            Console.WriteLine("Passed XLSX sheet selection, column mapping, dates, precision, refresh and invalid data checks.");
        }
        finally
        {
            SetSource(null);
            if (File.Exists(source)) File.Delete(source);
        }
    }
}
#endif
