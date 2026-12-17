using System;
using System.IO;
using Kvant.Editor;
using System.Linq;
using System.Windows.Forms;

class CheckDirect
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            string path = Path.GetFullPath(Guid.NewGuid().ToString("N") + ".kvantdemo");
            var file = DemoTableFile.Create(path, new Measurement[0]);
            using (var window = new DemoWindow(path, file, true))
            {
                bool asked = false;
                string db = Path.GetFullPath(@"Database\FreeMeasures.db");
                var header = ParadoxCopy.Inspect(db);
                if (header.Protected != (args[0] == "protected")) throw new Exception("Protection marker");
                Console.WriteLine("Header: {0} rows, protected={1}", header.Count, header.Protected);
                if (header.Protected)
                {
                    using (var stream = File.OpenRead(db))
                    {
                        try { ParadoxCopy.Read(stream, 1251); throw new Exception("Expected protected table"); }
                        catch (UnauthorizedAccessException)
                        {
                            if (stream.Position != 2048) throw new Exception("Read beyond header");
                        }
                    }
                }
                using (var timer = new Timer { Interval = 100 })
                {
                    bool ok = false;
                    timer.Tick += delegate
                    {
                        var form = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != window);
                        if (form == null) return;
                        timer.Stop();
                        string action = header.Protected ? "Прочитать активный лист Excel" : "Прочитать копию .DB";
                        ok = form.Controls.OfType<Button>().Any(b => b.Enabled && b.Text == action) &&
                            form.Controls.OfType<Label>().Any(l => l.Text.Contains("— " + header.Count));
                        form.Close();
                    };
                    timer.Start();
                    window.OpenExport(db);
                    if (!ok || file.SourceRows.Count != 0) throw new Exception("DB dialog failed");
                    Console.WriteLine("DB dialog: correct count, available actions, cancel without import");
                }
                window.ImportDatabase(db, false, delegate { asked = true; return null; });
                if (args[0] == "protected")
                {
                    if (!asked || file.SourceRows.Count != 0 || File.Exists(path + ".bak"))
                        throw new Exception("Password cancellation failed");
                    Console.WriteLine("Protected copy: requested password, cancelled, no import");
                }
                else
                {
                    if (asked || DemoTableFile.Open(path).SourceRows.Count != 21)
                        throw new Exception("Direct import failed");
                    window.ImportDatabase(db, true, delegate { throw new Exception("Unexpected prompt"); });
                    if (file.Session.View().Count != 21) throw new Exception("Duplicate");
                    window.SetSource(null);
                    Console.WriteLine("BDE: 21 rows, one-time import, reconnect without duplicates");
                }
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
