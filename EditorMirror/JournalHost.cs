using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal static partial class KvantBridge
{
    internal static IntPtr JournalFor(int pid)
    {
        var forms = Windows("TTFreeMeasureForm",IntPtr.Zero).Where(w => Pid(w) == pid).ToArray();
        if (forms.Length != 1 || Caption(forms[0]) != "Дежурная таблица") return IntPtr.Zero;
        return forms[0];
    }

    internal static bool JournalReady(IntPtr form, int pid)
    {
        return form != IntPtr.Zero && Pid(form) == pid && IsJournal(form) &&
            Windows("TNewDBGrid",form).Count == 1 && Windows("TDBGrid",form).Count == 1 &&
            MenuFor(pid) == IntPtr.Zero;
    }

    internal static bool CloseJournal(IntPtr form, int pid)
    {
        // Only dismiss the unedited journal that triggered this opening. Never close the client.
        return form != IntPtr.Zero && JournalFor(pid) == form && JournalReady(form,pid) &&
            PostMessage(form,16,IntPtr.Zero,IntPtr.Zero);
    }
}

internal static partial class KvantLaunch
{
    internal static void WatchJournal(string path, bool start, string tablePath)
    {
        path = Validate(path);
        using (var client = Connect(path, start))
        {
            if (client == null) return;
            bool first;
            using (var guard = new System.Threading.Mutex(false,@"Local\KvantMirror.Journal." + client.Id,out first))
            using (var context = new ApplicationContext())
            using (var timer = new Timer { Interval = 150 })
            {
                if (!first) return;
                // Leave a journal already in use at attachment alone.
                IntPtr seen = KvantBridge.JournalFor(client.Id);
                DemoWindow mirror = null;
                bool clientExitHandled = false;
                System.Threading.Mutex gate = null;
                bool busy = false;
                timer.Tick += delegate {
                    if (busy) return;
                    busy = true;
                    try
                    {
                        if (client.HasExited)
                        {
                            if (mirror == null) context.ExitThread();
                            else if (!clientExitHandled)
                            {
                                clientExitHandled = true;
                                mirror.CloseForClientExit();
                                if (mirror == null) context.ExitThread();
                            }
                            return;
                        }
                        if (mirror != null && (mirror.FetchingJournal || !mirror.Enabled)) return;
                        IntPtr journal = KvantBridge.JournalFor(client.Id);
                        if (journal == IntPtr.Zero) { seen = IntPtr.Zero; return; }
                        if (journal == seen || !KvantBridge.JournalReady(journal,client.Id)) return;
                        seen = journal;
                        if ((Control.ModifierKeys & Keys.Shift) != 0) return;
                        if (mirror == null)
                        {
                            bool available;
                            gate = new System.Threading.Mutex(false,@"Local\KvantMirror.Main",out available);
                            if (!available)
                            {
                                gate.Dispose();
                                gate = null;
                                RestoreMirror("KvantMirror.Main");
                                return;
                            }
                            Directory.CreateDirectory(Path.GetDirectoryName(tablePath));
                            var table = Program.OpenTable(tablePath,true);
                            if (table == null) return;
                            var window = new DemoWindow(tablePath,table,true);
                            try
                            {
                                window.BindClient(path);
                                window.BoundClient = client;
                                window.FormClosed += delegate {
                                    mirror = null;
                                    if (gate != null) { gate.Dispose(); gate = null; }
                                };
                                window.Show();
                                mirror = window;
                                if (!SetProp(window.Handle,"KvantMirror.Main",new IntPtr(1)))
                                    throw new InvalidOperationException("Не удалось зарегистрировать окно зеркала.");
                                window.ResumeWatch();
                            }
                            catch { window.Dispose(); mirror = null; throw; }
                        }
                        if (!client.HasExited && !mirror.FetchingJournal && mirror.Visible && mirror.Enabled && KvantBridge.CloseJournal(journal,client.Id))
                        {
                            mirror.BringToFront();
                            mirror.Activate();
                        }
                    }
                    catch (Exception error)
                    {
                        if (!client.HasExited) MessageBox.Show(error.Message,"Открытие зеркала КВАНТ");
                    }
                    finally
                    {
                        if (mirror == null && gate != null) { gate.Dispose(); gate = null; }
                        busy = false;
                    }
                };
                timer.Start();
                try { Application.Run(context); }
                finally { if (gate != null) gate.Dispose(); }
            }
        }
    }
}
