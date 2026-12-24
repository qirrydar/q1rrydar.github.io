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

    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
    private static bool OwnedBy(IntPtr window, int id)
    {
        int owner;
        return GetWindowThreadProcessId(window, out owner) != 0 && owner == id;
    }

    private static bool OurMirror(IntPtr window)
    {
        int id;
        if (GetWindowThreadProcessId(window, out id) == 0) return false;
        try
        {
            using (var proc = Process.GetProcessById(id))
                return String.Equals(proc.MainModule.FileName, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    private static void Activate(IntPtr w, int pid)
    {
        if (w == IntPtr.Zero || !OwnedBy(w, pid)) return;
        if (IsIconic(w)) ShowWindowAsync(w, 9);
        var popup = GetLastActivePopup(w);
        if (OwnedBy(popup, pid)) SetForegroundWindow(popup);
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
            if (GetProp(w, key) == IntPtr.Zero || !OurMirror(w)) return true;
            if (program != null && GetProp(w, ClientKey(program)) == IntPtr.Zero) return true;
            found = w;
            return false;
        }, IntPtr.Zero);
        if (program != null && found == IntPtr.Zero)
            throw new InvalidOperationException("Открытое зеркало не привязано к этому ярлыку. Сохраните правки, закройте зеркало и запустите ярлык снова. КВАНТ не запускался.");
        int pid;
        if (found == IntPtr.Zero || GetWindowThreadProcessId(found, out pid) == 0 || !OurMirror(found)) return false;
        Activate(found, pid);
        return true;
    }

    internal static string Validate(string path)
    {
        if (String.IsNullOrEmpty(path) || !String.Equals(Path.GetFileName(path), "kvant4.exe", StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Выберите установленный kvant4.exe.");
        return LaunchSafety.LocalFile(path);
    }

    private static string PinFile(string path)
    {
        using (var bytes = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(path.ToUpperInvariant())))
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "KvantMirror", LaunchSafety.Digest(bytes) + ".pin");
    }

    // Only a deliberate selection in the file picker can approve a new installation.
    internal static void Approve(string path, string digest)
    {
        string pin = PinFile(path);
        Directory.CreateDirectory(Path.GetDirectoryName(pin));
        LaunchSafety.LocalFile(pin, true);
        string temp = pin + "." + Guid.NewGuid().ToString("N");
        using (var file = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            byte[] data = System.Text.Encoding.ASCII.GetBytes(digest);
            file.Write(data, 0, data.Length);
        }
        try
        {
            if (File.Exists(pin)) File.Replace(temp, pin, null);
            else File.Move(temp, pin);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static FileStream CheckClient(string path, bool launching)
    {
        Validate(path);
        string pin = PinFile(path);
        if (!File.Exists(pin))
        {
            if (!launching) return LaunchSafety.Verified(path, LaunchSafety.ReferenceClient);
            throw new InvalidOperationException("Путь к КВАНТ ещё не подтверждён. Откройте KvantMirror.exe и создайте ярлык через меню «Вид».");
        }
        using (var file = File.Open(LaunchSafety.LocalFile(pin), FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var reader = new BinaryReader(file))
        {
            if (file.Length != 64)
                throw new InvalidDataException("Повреждена настройка запуска КВАНТ. Создайте ярлык заново.");
            return LaunchSafety.Verified(path, System.Text.Encoding.ASCII.GetString(reader.ReadBytes(64)));
        }
    }

    internal static Process RequireClient(string path, Process bound)
    {
        if (bound != null && bound.HasExited)
            throw new InvalidOperationException("КВАНТ закрыт. Сохраните правки и заново откройте журнал через ярлык.");
        var client = Attach(path);
        if (client == null) throw new InvalidOperationException("Сначала откройте КВАНТ и дождитесь окончания измерений.");
        try
        {
            if (bound != null && (bound.HasExited || client.Id != bound.Id))
                throw new InvalidOperationException("Процесс КВАНТ изменился. Откройте журнал заново.");
            if (!OwnedBy(client.MainWindowHandle, client.Id)) throw new InvalidOperationException("Дождитесь загрузки КВАНТ.");
            return client;
        }
        catch { client.Dispose(); throw; }
    }

    internal static void FocusClient(Process client) { Activate(client.MainWindowHandle, client.Id); }

    private static Process Attach(string path)
    {
        var client = LaunchSafety.FindClient(path);
        if (client == null) return null;
        try
        {
            using (CheckClient(client.MainModule.FileName, false)) return client;
        }
        catch { client.Dispose(); throw; }
    }

    internal static Process Connect(string path, bool start)
    {
        if (!start) return Attach(path);
        using (var gate = new System.Threading.Mutex(false, @"Local\Kvant2A.StartWithMirror"))
        {
            try { if (!gate.WaitOne(0)) throw new InvalidOperationException("КВАНТ уже запускается. Дождитесь загрузки."); }
            catch (System.Threading.AbandonedMutexException) { }
            try
            {
                var client = Attach(path);
                if (client != null)
                {
                    try { FocusClient(client); return client; }
                    catch { client.Dispose(); throw; }
                }
                using (CheckClient(path, true)) return LaunchSafety.Start(path);
            }
            finally { gate.ReleaseMutex(); }
        }
    }

    internal static void WriteShortcut(string link, string program)
    {
        program = Validate(program);
        LaunchSafety.LocalFile(link, true);
        if (!String.Equals(Path.GetExtension(link), ".lnk", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Ожидается ярлык Windows.");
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
    internal Process BoundClient { get; set; }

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
        {
            if (picker.ShowDialog(this) != DialogResult.OK) return null;
            return KvantLaunch.Validate(picker.FileName);
        }
    }

    private void SwitchClient()
    {
        if (BoundClient != null && BoundClient.HasExited)
            throw new InvalidOperationException("КВАНТ уже закрыт. Сохраните правки и снова запустите ярлык.");
        using (var client = KvantLaunch.Connect(ClientPath, false))
        {
            if (client != null)
            {
                if (BoundClient != null && (BoundClient.HasExited || client.Id != BoundClient.Id))
                    throw new InvalidOperationException("КВАНТ перезапущен. Откройте журнал заново.");
                KvantLaunch.FocusClient(client);
                return;
            }
        }
        if (BoundClient != null) throw new InvalidOperationException("КВАНТ закрыт. Откройте журнал заново.");
        if (ClientPath == null) BindClient(ConfirmClient());
        if (ClientPath != null) using (KvantLaunch.Connect(ClientPath, true)) { }
    }

    private string ConfirmClient()
    {
        var path = PickClient();
        if (path == null) return null;
        using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var digest = LaunchSafety.Digest(file);
            if (MessageBox.Show(this, "Разрешить запуск этой копии КВАНТ?\n\n" + path +
                "\nSHA-256\n" + digest + "\n\nПодтвердите, только если доверяете программе и папке установки.",
                "Проверка КВАНТ", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return null;
            KvantLaunch.Approve(path, digest);
        }
        return path;
    }

    private void CreateJointShortcut()
    {
        string selected = ConfirmClient();
        if (selected == null) return;
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string name = "КВАНТ + зеркало";
        string link = Path.Combine(folder, name + ".lnk");
        for (int n = 2; File.Exists(link); n++)
            link = Path.Combine(folder, name + " (" + n + ").lnk");
        KvantLaunch.WriteShortcut(link, selected);
        if (BoundClient == null) BindClient(selected);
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
