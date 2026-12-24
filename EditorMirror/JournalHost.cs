using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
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
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rectangle bounds);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(
        IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    private static readonly IntPtr WindowTop = IntPtr.Zero;

    private static Rectangle JournalBounds(Rectangle bounds, DemoWindow mirror)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return mirror.Bounds;
        var area = Screen.FromRectangle(bounds).WorkingArea;
        int width = Math.Min(area.Width, Math.Max(mirror.MinimumSize.Width, bounds.Width));
        int height = Math.Min(area.Height, Math.Max(mirror.MinimumSize.Height, bounds.Height));
        int x = Math.Max(area.Left, Math.Min(bounds.Left, area.Right - width));
        int y = Math.Max(area.Top, Math.Min(bounds.Top, area.Bottom - height));
        return new Rectangle(x, y, width, height);
    }

    internal static void PlaceMirror(DemoWindow mirror, Rectangle bounds)
    {
        mirror.StartPosition = FormStartPosition.Manual;
        if (mirror.WindowState != FormWindowState.Normal) mirror.WindowState = FormWindowState.Normal;
        mirror.Bounds = bounds;
        // Put the replacement above normal windows and activate it after the client journal closes.
        if (!SetWindowPos(mirror.Handle, WindowTop, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0040))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        mirror.BringToFront();
        SetForegroundWindow(mirror.Handle);
        mirror.Activate();
    }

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
                int pendingRaise = 0;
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
                        if (mirror != null && (mirror.FetchingJournal || !mirror.Enabled))
                        {
                            pendingRaise = 0;
                            return;
                        }
                        IntPtr journal = KvantBridge.JournalFor(client.Id);
                        // Delphi may activate its main form after processing the posted WM_CLOSE.
                        if (pendingRaise > 0)
                        {
                            pendingRaise--;
                            if (journal == IntPtr.Zero)
                            {
                                pendingRaise = 0;
                                if (mirror != null && mirror.Visible && mirror.WindowState == FormWindowState.Normal &&
                                    OwnedBy(GetForegroundWindow(), client.Id))
                                {
                                    // Windows can deny foreground focus to an existing background form.
                                    // Raise it once without leaving it pinned above other applications.
                                    const uint keepBoundsAndFocus = 0x0001 | 0x0002 | 0x0010;
                                    var handle = mirror.Handle;
                                    if (SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, keepBoundsAndFocus))
                                    {
                                        if (!SetWindowPos(handle, new IntPtr(-2), 0, 0, 0, 0, keepBoundsAndFocus))
                                            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                                    }
                                    SetForegroundWindow(handle);
                                }
                            }
                        }
                        if (journal == IntPtr.Zero) { seen = IntPtr.Zero; return; }
                        if (journal == seen || !KvantBridge.JournalReady(journal,client.Id)) return;
                        seen = journal;
                        Rectangle rect;
                        if (!GetWindowRect(journal, out rect)) return;
                        // Native RECT stores right and bottom edges.
                        var journalBounds = Rectangle.FromLTRB(rect.X, rect.Y, rect.Width, rect.Height);
                        if (journalBounds.Width <= 0 || journalBounds.Height <= 0) return;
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
                                window.StartPosition = FormStartPosition.Manual;
                                window.Bounds = JournalBounds(journalBounds, window);
                                window.BindClient(path);
                                window.BoundClient = client;
                                window.FormClosed += delegate {
                                    pendingRaise = 0;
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
                            pendingRaise = 12;
                            PlaceMirror(mirror, JournalBounds(journalBounds, mirror));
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
