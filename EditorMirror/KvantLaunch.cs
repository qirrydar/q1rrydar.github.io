using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.VisualBasic;

internal static partial class KvantLaunch
{
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr w, int mode);
    [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr w);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern bool SetProp(IntPtr w, string key, IntPtr value);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr GetProp(IntPtr w, string key);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr RemoveProp(IntPtr w, string key);
    private delegate bool Visitor(IntPtr w, IntPtr arg);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visitor callback, IntPtr arg);

    private static void Activate(IntPtr w)
    {
        if (w == IntPtr.Zero) return;
        if (IsIconic(w)) ShowWindowAsync(w, 9);
        SetForegroundWindow(GetLastActivePopup(w));
    }

    private static string ClientKey(string program)
    {
        using (var hash = System.Security.Cryptography.SHA256.Create())
            return "KvantMirror.Client." + Convert.ToBase64String(hash.ComputeHash(
                System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(program).ToUpperInvariant())));
    }

    internal static void MarkClient(IntPtr window, string previous, string current)
    {
        if (previous != null) RemoveProp(window, ClientKey(previous));
        if (current != null && !SetProp(window, ClientKey(current), new IntPtr(1)))
            throw new InvalidOperationException("Не удалось зарегистрировать путь КВАНТ для повторного запуска.");
    }

    internal static bool RestoreMirror(string key, string program = null)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr w, IntPtr unused) {
            if (GetProp(w, key) == IntPtr.Zero) return true;
            found = w;
            return false;
        }, IntPtr.Zero);
        Activate(found);
        if (program != null && (found == IntPtr.Zero || GetProp(found, ClientKey(program)) == IntPtr.Zero))
            throw new InvalidOperationException("Открытое зеркало не привязано к этому ярлыку. Сохраните правки, закройте зеркало и запустите ярлык снова. КВАНТ не запускался.");
        return found != IntPtr.Zero;
    }

    internal static string Validate(string path)
    {
        if (String.IsNullOrEmpty(path) || !Path.IsPathRooted(path) ||
            !String.Equals(Path.GetFileName(path), "kvant4.exe", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(path))
            throw new FileNotFoundException("Не найден kvant4.exe. Выберите программу заново через стрелку рядом с «КВАНТ».");
        return Path.GetFullPath(path);
    }

    private static IntPtr ClientWindow(string path, out bool running)
    {
        var clients = Process.GetProcessesByName("kvant4");
        try
        {
            if (clients.Length > 1)
                throw new InvalidOperationException("Открыто несколько копий КВАНТ. Оставьте одну нужную копию.");
            running = clients.Length == 1;
            if (!running) return IntPtr.Zero;
            if (path != null && !String.Equals(clients[0].MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Уже запущен КВАНТ из другой папки. Проверьте путь в ярлыке.");
            return clients[0].MainWindowHandle;
        }
        finally { foreach (var client in clients) client.Dispose(); }
    }

    internal static void RequireClient(string path)
    {
        bool running;
        if (ClientWindow(path, out running) == IntPtr.Zero)
            throw new InvalidOperationException(running ? "Дождитесь загрузки КВАНТ." :
                "Сначала откройте КВАНТ кнопкой «КВАНТ» и дождитесь окончания измерений.");
    }

    internal static bool ShowClient(string path, bool start)
    {
        using (var gate = new System.Threading.Mutex(false, @"Local\Kvant2A.StartWithMirror"))
        {
            try { if (!gate.WaitOne(0)) throw new InvalidOperationException("КВАНТ уже запускается. Дождитесь загрузки."); }
            catch (System.Threading.AbandonedMutexException) { }
            try
            {
                bool running;
                IntPtr window = ClientWindow(path, out running);
                if (running) { Activate(window); return true; }
                if (!start) return false;
                string program = Validate(path);
                using (Process.Start(new ProcessStartInfo(program) {
                    WorkingDirectory = Path.GetDirectoryName(program), UseShellExecute = true
                })) { }
                return true;
            }
            finally { gate.ReleaseMutex(); }
        }
    }

    internal static void WriteShortcut(string link, string program)
    {
        program = Validate(program);
        if (File.Exists(link)) throw new IOException("Ярлык уже существует. Выберите другое имя.");
        object shell = Interaction.CreateObject("WScript.Shell");
        object shortcut = Interaction.CallByName(shell, "CreateShortcut", CallType.Method, link);
        Interaction.CallByName(shortcut, "TargetPath", CallType.Let, Application.ExecutablePath);
        Interaction.CallByName(shortcut, "WorkingDirectory", CallType.Let, Application.StartupPath);
        Interaction.CallByName(shortcut, "Arguments", CallType.Let, "--together \"" + program + "\"");
        Interaction.CallByName(shortcut, "Save", CallType.Method);
        if (!File.Exists(link)) throw new IOException("Windows не создала ярлык.");
    }
}

internal sealed partial class DemoWindow
{
    internal string ClientPath { get; private set; }

    internal void BindClient(string program)
    {
        KvantLaunch.MarkClient(Handle, ClientPath, program);
        ClientPath = program;
    }

    private string PickClient()
    {
        using (var picker = new OpenFileDialog {
            Title = "Выберите установленный КВАНТ-2А на рабочем ПК", Filter = "КВАНТ-2А|kvant4.exe",
            FileName = "kvant4.exe", RestoreDirectory = true })
            return picker.ShowDialog(this) == DialogResult.OK ? KvantLaunch.Validate(picker.FileName) : null;
    }

    private void SwitchClient()
    {
        if (KvantLaunch.ShowClient(ClientPath, false)) return;
        if (ClientPath == null) BindClient(PickClient());
        if (ClientPath != null) KvantLaunch.ShowClient(ClientPath, true);
    }

    private void CreateJointShortcut()
    {
        string selected = PickClient();
        if (selected == null) return;
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string name = "КВАНТ + зеркало";
        string link = Path.Combine(folder, name + ".lnk");
        for (int n = 2; File.Exists(link); n++)
            link = Path.Combine(folder, name + " (" + n + ").lnk");
        KvantLaunch.WriteShortcut(link, selected);
        BindClient(selected);
        MessageBox.Show(this, "На рабочем столе создан ярлык «" + Path.GetFileNameWithoutExtension(link) +
            "».\n\n" + selected + "\n\nЗакройте отдельное зеркало и запускайте КВАНТ этим ярлыком. Откройте «Журналы» → «Дежурная таблица». " +
            "После завершения измерений нажмите «Получить всё из КВАНТ».", "Совместный запуск");
    }

    private void AddClientButton(ToolStrip strip)
    {
        var client = new ToolStripSplitButton("КВАНТ") {
            ToolTipText = "Перейти в КВАНТ или запустить его. Стрелка открывает настройку ярлыка."
        };
        client.ButtonClick += delegate { Run(SwitchClient); };
        client.DropDownItems.Add("Создать ярлык «КВАНТ + зеркало»…", null, delegate { Run(CreateJointShortcut); });
        client.DropDownItems.Add("Как перенести измерения?", null, delegate {
            MessageBox.Show(this, "1. Дождитесь окончания измерений и закройте диалоги КВАНТ.\n" +
                "2. Откройте «Журналы» → «Дежурная таблица». Выберите «Вид» → «Получить всё из КВАНТ». Это изменит фильтры и выделение. " +
                "Дождитесь чтения параллельных определений. Не перемещайте окно КВАНТ и не меняйте строку.\n" +
                "3. Сверьте количество строк и определений и подтвердите импорт. Изменения сохраняются только в зеркале.\n\n" +
                "«Только текущая выборка» сохраняет фильтры. Эта команда и «Лист Excel» переносят только содержимое выгрузки.",
                "Из КВАНТ в зеркало");
        });
        strip.Items.Add(client);
    }
}
