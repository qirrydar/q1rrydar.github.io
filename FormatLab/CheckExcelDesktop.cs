using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Kvant.Editor;

// Run only on a development PC, without other Excel instances. Never save a workbook.
internal static class CheckExcelDesktop
{
    [STAThread]
    static int Main()
    {
        if (System.Diagnostics.Process.GetProcessesByName("EXCEL").Length != 0)
            throw new InvalidOperationException("Close Excel before testing.");
        dynamic excel = Activator.CreateInstance(Type.GetTypeFromProgID("Excel.Application", true));
        dynamic book = null;
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".kvantdemo");
        try
        {
            book = excel.Workbooks.Add();
            dynamic sheet = book.Worksheets[1];
            sheet.Name = "Проверка";
            dynamic area = sheet.Range["B3:G5"];
            area.Value2 = new object[,] {
                {"ID", "Дата", "Название", "Элемент", "В образце", "ОСКО"},
                {301, 45292.5, "Учебная А", "Pb", 1.23456789012345, 0.125},
                {302, 45293.25, "Учебная Б", "Cu", -0.05125, null}
            };
            area.Select();
            var file = DemoTableFile.Create(path, new Measurement[0]);
            foreach (bool full in new[] { false, true })
            {
                if (full) sheet.Range["B3"].Select();
                var table = new ExcelSelection().Read((object)excel, full);
                string[] fields;
                var records = new ExportMap(table, table.GuessHeader()).Parse(table, out fields);
                if (records.Count != 2 || records[0].Name != "Учебная А" ||
                    records[0].Timestamp != new DateTime(2024,1,1,12,0,0) ||
                    (double)records[0].Get("Conc") != 1.23456789012345 ||
                    (double)records[1].Get("Conc") != -0.05125 || records[1].Get("RSKO") != null)
                    throw new Exception("Values differ");
                if (MirrorSource.Synchronize(file, records, fields) != (full ? 0 : 2)) throw new Exception("Reimport");
                file.Save();
                file = DemoTableFile.Open(path);
                Console.WriteLine("Passed Excel " + excel.Version + (full ? " UsedRange" : " Selection"));
            }
            sheet.Range["F4"].Formula = "=1+2";
            try { new ExcelSelection().Read((object)excel, true); throw new Exception("Unexpected formula"); }
            catch (InvalidOperationException ex) { if (!ex.Message.Contains("формул")) throw; }
            Console.WriteLine("Passed formula rejection");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally
        {
            if (book != null) book.Close(false);
            excel.Quit();
            Marshal.ReleaseComObject((object)excel);
            foreach (string name in new[] {path,path+".bak",path+".lock"}) if(File.Exists(name)) File.Delete(name);
        }
    }
}
