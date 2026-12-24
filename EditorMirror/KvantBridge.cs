using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// Drives the visible export commands of the Russian Delphi client. No global input or database writes.
internal static partial class KvantBridge
{
    private delegate bool Visitor(IntPtr w, IntPtr param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visitor visitor, IntPtr param);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, Visitor visitor, IntPtr param);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr w, out int id);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr w);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr w, StringBuilder value, int size);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr w, StringBuilder value, int size);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr w, int msg, IntPtr arg, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr w, int msg, IntPtr arg, IntPtr data, int flags, int ms, out IntPtr result);
    [DllImport("user32.dll")] private static extern IntPtr GetMenu(IntPtr w);
    [DllImport("user32.dll")] private static extern IntPtr GetSubMenu(IntPtr menu, int index);
    [DllImport("user32.dll")] private static extern int GetMenuItemID(IntPtr menu, int index);
    [DllImport("user32.dll")] private static extern int GetMenuState(IntPtr menu, int item, int flags);
    [DllImport("user32.dll")] private static extern int GetMenuItemCount(IntPtr menu);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetMenuString(IntPtr menu, int item, StringBuilder text, int length, int flags);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr w, IntPtr dc, int flags);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr w, out Rectangle rect);
    [DllImport("oleacc.dll")] private static extern int AccessibleObjectFromWindow(IntPtr w, uint objectId, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out object result);

    private static int Pid(IntPtr w)
    {
        int id;
        GetWindowThreadProcessId(w, out id);
        return id;
    }

    private static List<IntPtr> Windows(string cls, IntPtr parent, int ownerPid = 0)
    {
        var list = new List<IntPtr>();
        var name = new StringBuilder(80);
        Visitor visit = delegate(IntPtr w, IntPtr param) {
            if (!IsWindowVisible(w) || (ownerPid != 0 && Pid(w) != ownerPid)) return true;
            if (GetClassName(w, name, name.Capacity) == cls.Length && name.ToString() == cls) list.Add(w);
            return true;
        };
        if (parent == IntPtr.Zero) EnumWindows(visit, IntPtr.Zero);
        else EnumChildWindows(parent, visit, IntPtr.Zero);
        return list;
    }

    private static bool IsJournal(IntPtr form)
    {
        if (Caption(form) != "Дежурная таблица" || !IsWindowEnabled(form) || IsIconic(form)) return false;
        using (var proc = Process.GetProcessById(Pid(form)))
            return String.Equals(proc.ProcessName, "kvant4", StringComparison.OrdinalIgnoreCase);
    }

    private static bool KnownToolbar(IntPtr bar)
    {
        // TRxSpeedButton has no HWND. Match the first five button labels from 2.9.4.2 at 96 DPI.
        // On any other layout leave the click to the operator.
        Rectangle extent;
        if (!IsWindowEnabled(bar) || !GetClientRect(bar, out extent) || extent.Width < 360 || extent.Height != 27) return false;
        using (var bitmap = new Bitmap(360, 27))
        using (var g = Graphics.FromImage(bitmap))
        using (var hash = SHA256.Create())
        {
            IntPtr dc = g.GetHdc();
            try { if (!PrintWindow(bar, dc, 1)) return false; }
            finally { g.ReleaseHdc(dc); }
            var mask = ToolbarMask(bitmap);
            return Convert.ToBase64String(hash.ComputeHash(mask)) == "6pinuMh0hG27gRu3ijZW4rZsfCmtTWfL1yhvYJXma3M=";
        }
    }

    internal static byte[] ToolbarMask(Bitmap bitmap)
    {
        var mask = new byte[354 * 19];
        var data = bitmap.LockBits(new Rectangle(0, 4, 354, 19), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var pixels = new byte[354 * 4];
            int pos = 0;
            for (int y = 0; y < 19; y++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, 0, pixels.Length);
                for (int x = 0; x < pixels.Length; x += 4)
                {
                    int b = pixels[x], g = pixels[x+1], r = pixels[x+2];
                    mask[pos++] = (byte)(Math.Max(r, Math.Max(g, b)) + Math.Min(r, Math.Min(g, b)) <= 229 ? 1 : 0);
                }
            }
        }
        finally { bitmap.UnlockBits(data); }
        return mask;
    }

    private static void Send(int pid, IntPtr w, int message, IntPtr arg, IntPtr data)
    {
        if (Pid(w) != pid || !PostMessage(w, message, arg, data)) throw new InvalidOperationException("КВАНТ не принял команду.");
    }

    private static IntPtr MenuFor(int pid)
    {
        return Windows("#32768", IntPtr.Zero).FirstOrDefault(w => Pid(w) == pid);
    }

    private static void ToolbarClick(IntPtr bar, int pid, int x)
    {
        if (Pid(bar) != pid || !IsWindowVisible(bar) || MenuFor(pid) != IntPtr.Zero || !KnownToolbar(bar))
            throw new InvalidOperationException("Панель КВАНТ изменилась. Используйте ручной экспорт и «Лист Excel».");
        var point = new IntPtr(x + (13 << 16));
        Send(pid, bar, 513, new IntPtr(1), point);
        Send(pid, bar, 514, IntPtr.Zero, point);
    }

    private static IntPtr Request(int pid, IntPtr window, int message)
    {
        IntPtr result;
        if (Pid(window) != pid || SendMessageTimeout(window, message, IntPtr.Zero, IntPtr.Zero, 2, 700, out result) == IntPtr.Zero)
            throw new InvalidOperationException("Окно КВАНТ не отвечает.");
        return result;
    }

    private static string Caption(IntPtr w)
    {
        var title = new StringBuilder(128);
        GetWindowText(w, title, title.Capacity);
        return title.ToString();
    }

    private static string MenuTitle(IntPtr menu, int index)
    {
        var title = new StringBuilder(100);
        GetMenuString(menu, index, title, title.Capacity, 1024);
        return title.ToString();
    }

    private static IntPtr WaitForMenu(int pid)
    {
        for (int i = 0; i < 35; i++)
        {
            Thread.Sleep(50);
            var menu = MenuFor(pid);
            if (menu != IntPtr.Zero) return menu;
        }
        throw new InvalidOperationException("Не найдено меню КВАНТ. Выделите образцы и нажмите Excel вручную.");
    }

    private static void Choose(int pid, IntPtr popup, IntPtr menu, int index)
    {
        if (index >= 0)
        {
            for (int i = 0; i <= index; i++) Send(pid, popup, 256, new IntPtr(40), IntPtr.Zero);
            for (int i = 0; i < 15 && (GetMenuState(menu,index,1024) & 128) == 0; i++) Thread.Sleep(30);
            if (!IsWindowVisible(popup) || Request(pid, popup,0x1e1) != menu || (GetMenuState(menu,index,1024) & 131) != 128)
            {
                if (IsWindowVisible(popup)) Send(pid, popup, 256, new IntPtr(27), IntPtr.Zero);
                throw new InvalidOperationException("Нужная команда КВАНТ не выделена. Используйте ручной экспорт.");
            }
        }
        Send(pid, popup, 256, new IntPtr(index < 0 ? 27 : 13), IntPtr.Zero);
        for (int i = 0; i < 40 && IsWindowVisible(popup); i++) Thread.Sleep(50);
        if (IsWindowVisible(popup)) throw new InvalidOperationException("Меню КВАНТ не закрылось.");
        Thread.Sleep(100);
    }

    private static void ShowColumns(IntPtr bar, int pid)
    {
        // Only enable missing display fields, never change the underlying measurements.
        string[] fields = { "Дата", "Время", "Название", "Элемент", "Концентрация в образце",
            "абс. СКО", "отн. СКО", "Концентрация в пробе" };
        int previous = 0;
        for (;;)
        {
            ToolbarClick(bar, pid, 48);
            IntPtr popup = WaitForMenu(pid), menu = Request(pid, popup, 0x1e1);
            int next = -1;
            for (int i = 1; i <= fields.Length; i++)
            {
                if (MenuTitle(menu,i) != fields[i-1])
                {
                    Choose(pid, popup, menu, -1);
                    throw new InvalidOperationException("Меню «Вид» отличается от проверенной версии. Выполните выгрузку вручную.");
                }
                if (next < 0 && (GetMenuState(menu,i,1024) & 8) == 0) next = i;
            }
            if (next >= 0 && next <= previous)
            {
                Choose(pid, popup, menu, -1);
                throw new InvalidOperationException("Не удалось включить столбцы «Время» и «абс. СКО». Проверьте меню «Вид».");
            }
            Choose(pid, popup, menu, next);
            if (next < 0) return;
            previous = next;
        }
    }

    private static void AllDates(IntPtr bar, int pid)
    {
        ToolbarClick(bar, pid, 108);
        IntPtr query = IntPtr.Zero;
        for (int i = 0; i < 35 && query == IntPtr.Zero; i++)
        {
            Thread.Sleep(50);
            query = Windows("TFreeMeasureQueryForm", IntPtr.Zero).FirstOrDefault(w => Pid(w)==pid && Caption(w)=="Выборка");
        }
        if (query == IntPtr.Zero) throw new InvalidOperationException("Не открылась «Выборка».");
        var checks = Windows("TCheckBox", query).ToDictionary(Caption);
        var ok = Windows("TBitBtn", query).SingleOrDefault(w => Caption(w)=="OK");
        var names = new[] { "Все элементы", "С", "По" };
        if (checks.Count!=3 || !names.All(checks.ContainsKey) || ok==IntPtr.Zero)
            throw new InvalidOperationException("Не удалось проверить фильтры. Настройте выборку в КВАНТ вручную.");
        foreach (var name in names)
        {
            int target = name == names[0] ? 1 : 0;
            if (Request(pid, checks[name],240).ToInt32() != target) Request(pid, checks[name],245);
            if (Request(pid, checks[name],240).ToInt32() != target)
                throw new InvalidOperationException("Проверьте настройки в окне «Выборка».");
        }
        Send(pid, ok,245,IntPtr.Zero,IntPtr.Zero);
        for(int i=0;i<80 && IsWindowVisible(query);i++) Thread.Sleep(50);
        if(IsWindowVisible(query)) throw new InvalidOperationException("КВАНТ не завершил выборку.");
    }

    private static void SelectRows(IntPtr grid, int pid)
    {
        if (MenuFor(pid) != IntPtr.Zero) throw new InvalidOperationException("Закройте меню КВАНТ и повторите.");
        Send(pid, grid, 0x7B, grid, new IntPtr(-1));
        IntPtr popup = WaitForMenu(pid), menu = Request(pid, popup, 0x1e1);
        if (GetMenuItemCount(menu) != 1 || MenuTitle(menu,0) != "выделить все образцы")
        {
            Choose(pid, popup, menu, -1);
            throw new InvalidOperationException("Не распознано меню выбора образцов. Выделите строки вручную и нажмите Excel.");
        }
        Choose(pid, popup, menu, 0);
    }

    private static void OpenJournal(int pid)
    {
        var main = Windows("TMainForm", IntPtr.Zero).Where(w => Pid(w) == pid && Caption(w) == "Квант-2А" &&
            IsWindowEnabled(w) && !IsIconic(w)).ToArray();
        if (main.Length != 1) return;
        using (var proc = Process.GetProcessById(pid))
            if (!String.Equals(proc.ProcessName, "kvant4", StringComparison.OrdinalIgnoreCase)) return;
        IntPtr menu = GetMenu(main[0]);
        for (int i = 0; i < GetMenuItemCount(menu); i++)
        {
            if (MenuTitle(menu,i).Replace("&","") != "Журналы") continue;
            var sub = GetSubMenu(menu,i);
            for (int j = 0; j < GetMenuItemCount(sub); j++)
            {
                if (MenuTitle(sub,j).Replace("&","") != "Дежурная таблица" || (GetMenuState(sub,j,1024) & 3) != 0) continue;
                int id = GetMenuItemID(sub,j);
                if (id <= 0 || MenuFor(pid) != IntPtr.Zero) return;
                Send(pid, main[0], 273, new IntPtr(id), IntPtr.Zero);
                for (int k = 0; k < 50; k++)
                {
                    Thread.Sleep(100);
                    if (Windows("TTFreeMeasureForm", IntPtr.Zero).Any(w => Pid(w)==pid && IsJournal(w)))
                    {
                        Thread.Sleep(250);
                        return;
                    }
                }
                return;
            }
        }
    }

    internal static HashSet<int> Start(int pid, bool allDates, SeriesReader reader, Action<int,int> progress)
    {
        if (allDates && Windows("TTFreeMeasureForm", IntPtr.Zero).All(w => Pid(w) != pid)) OpenJournal(pid);
        var form = JournalFor(pid);
        if (!JournalReady(form,pid))
            throw new InvalidOperationException("Откройте в одном окне КВАНТ «Журналы» → «Дежурная таблица» и закройте диалоги.");
        var bars = Windows("TToolBar", form);
        var grids = Windows("TNewDBGrid", form);
        if (bars.Count != 1 || grids.Count != 1 || Pid(bars[0]) != pid || Pid(grids[0]) != pid || !KnownToolbar(bars[0]))
            throw new InvalidOperationException("Не удалось проверить кнопку Excel. В КВАНТ выделите нужные образцы и нажмите Excel. В зеркале выберите «Лист Excel».");
        if (Type.GetTypeFromProgID("Excel.Application") == null)
            throw new InvalidOperationException("Для экспорта требуется установленный Microsoft Excel.");
        ShowColumns(bars[0], pid);
        if (allDates) AllDates(bars[0], pid);
        if (Pid(form) != pid || !IsJournal(form)) throw new InvalidOperationException("Закройте диалоговые окна КВАНТ.");
        if (reader != null) reader.Capture(pid,form,grids[0],progress);
        progress(0,0);
        SelectRows(grids[0], pid);
        if (Pid(form) != pid || !IsJournal(form) || Pid(bars[0]) != pid || !KnownToolbar(bars[0]))
            throw new InvalidOperationException("Окно КВАНТ изменилось. Экспорт остановлен.");
        var previous = new HashSet<int>();
        foreach (var proc in Process.GetProcessesByName("EXCEL")) using (proc) previous.Add(proc.Id);
        ToolbarClick(bars[0], pid, 324);
        return previous;
    }

    internal static ExportTable NewSheet(HashSet<int> previous)
    {
        var windows = Windows("XLMAIN", IntPtr.Zero).Where(w => !previous.Contains(Pid(w))).ToArray();
        if (windows.Length == 0) return null;
        if (windows.Length != 1) throw new InvalidOperationException("Открыто несколько новых окон Excel. Выберите нужное и нажмите «Лист Excel».");
        using (var process = Process.GetProcessById(Pid(windows[0])))
            if (!String.Equals(process.ProcessName, "EXCEL", StringComparison.OrdinalIgnoreCase)) return null;
        var grid = Windows("EXCEL7", windows[0]).FirstOrDefault();
        if (grid == IntPtr.Zero || Pid(grid) != Pid(windows[0])) return null;
        var iid = new Guid("00020400-0000-0000-C000-000000000046");
        object window;
        if (AccessibleObjectFromWindow(grid, 0xFFFFFFF0, ref iid, out window) != 0 || window == null) return null;
        try { return new ExcelSelection().Read(window, true); }
        finally { Marshal.ReleaseComObject(window); }
    }

    internal static bool Matches(ExportTable table)
    {
        if (table == null || table.Rows.Count < 2) return false;
        var map = new ExportMap(table, 0);
        return new[] { "DT", "Name", "Element", "Conc", "Razm" }.All(map.Fields.Contains);
    }

    internal static bool Stable(ExportTable previous, ExportTable next)
    {
        return Matches(next) && previous != null && previous.Sheet == next.Sheet &&
            previous.Date1904 == next.Date1904 && previous.Rows.Count == next.Rows.Count &&
            previous.Rows.Zip(next.Rows, (a,b) => a.Number == b.Number && a.Cells.SequenceEqual(b.Cells) &&
                a.Numeric.SetEquals(b.Numeric) && a.Invalid.SetEquals(b.Invalid)).All(equal => equal);
    }
}
