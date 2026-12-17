using System;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class Offline
{
    private enum WindowState { Waiting, Splash, Dialog, Main }
    private delegate bool Callback(IntPtr window, IntPtr data);

    [DllImport("user32.dll")] private static extern bool EnumWindows(Callback callback, IntPtr data);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int size);

    private static WindowState State(int id)
    {
        WindowState state = WindowState.Waiting;
        EnumWindows(delegate(IntPtr window, IntPtr data)
        {
            int pid;
            GetWindowThreadProcessId(window, out pid);
            if (pid != id || !IsWindowVisible(window)) return true;
            var name = new StringBuilder(128);
            GetClassName(window, name, name.Capacity);
            switch (name.ToString())
            {
                case "TMainForm": state = WindowState.Main; return false;
                case "TSplashScreenForm":
                    if (state == WindowState.Waiting) state = WindowState.Splash;
                    break;
                case "#32770": case "TMessageForm": state = WindowState.Dialog; break;
            }
            return true;
        }, IntPtr.Zero);
        return state;
    }

    private static void CheckVirtualPair()
    {
        var info = new ProcessStartInfo(
            @"C:\Program Files\FabulaTech\Virtual Serial Port Kit\amd64\VSPKCmd.exe", "list pairs /info")
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
        };
        using (var tool = Process.Start(info))
        {
            if (!tool.WaitForExit(5000) || tool.ExitCode != 0 ||
                !Array.Exists(tool.StandardOutput.ReadToEnd().Split('\n'), line => line.Trim() == "COM2 <--> COM3"))
                throw new Exception("Виртуальная пара FabulaTech COM2–COM3 недоступна.");
        }
    }

    private static void FinishOfflineStartup(Process app, string program)
    {
        using (var port = new SerialPort("COM3", 9600))
        {
            port.WriteTimeout = 500;
            var timer = Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < 45000)
            {
                if (app.HasExited)
                {
                    string detail = "";
                    try { detail = " Код 0x" + app.ExitCode.ToString("X8") + "."; }
                    catch (InvalidOperationException) { } // Windows may have released the process.
                    throw new Exception("КВАНТ завершился при запуске." + detail + Environment.NewLine + program);
                }
                WindowState state = State(app.Id);
                if (state == WindowState.Main) return;
                if (state == WindowState.Splash && timer.ElapsedMilliseconds >= 2000)
                {
                    if (!port.IsOpen) port.Open();
                    port.Write("\r\n");
                    if (port.BytesToRead > 0) port.DiscardInBuffer();
                }
                else if (port.IsOpen) port.Close();
                Thread.Sleep(80);
            }
            throw new Exception("Время ожидания истекло. Проверьте окно КВАНТ.");
        }
    }

    private static Process FindRunning(string path)
    {
        int session;
        using (var self = Process.GetCurrentProcess()) session = self.SessionId;
        foreach (Process candidate in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
        {
            try
            {
                if (candidate.SessionId != session || candidate.HasExited) continue;
                if (String.Equals(candidate.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
                    return Process.GetProcessById(candidate.Id);
                if (candidate.ProcessName.Equals("kvant4", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Уже запущена другая копия КВАНТ.");
            }
            catch (InvalidOperationException) { if (!candidate.HasExited) throw; }
            finally { candidate.Dispose(); }
        }
        return null;
    }

    private static Process Start(string path)
    {
        return Process.Start(new ProcessStartInfo(path)
        {
            WorkingDirectory = Path.GetDirectoryName(path), UseShellExecute = false
        });
    }

    private static void Run(bool offline)
    {
        string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Quant2A-Run");
        string program = Path.Combine(directory, "kvant4.exe");
        string mirror = Path.Combine(directory, "KvantMirror.exe");
        using (var existing = FindRunning(program))
        {
            bool assist = offline && (existing == null || State(existing.Id) != WindowState.Main);
            if (assist) CheckVirtualPair();
            using (var launched = existing == null ? Start(program) : null)
            {
                string mirrorError = null;
                try
                {
                    using (var runningMirror = FindRunning(mirror))
                    {
                        if (runningMirror == null) Start(mirror).Dispose();
                    }
                }
                catch (Exception error) { mirrorError = error.Message; }
                if (assist) FinishOfflineStartup(existing ?? launched, program);
                if (mirrorError != null)
                    throw new Exception("Не удалось открыть KvantMirror. " + mirror + Environment.NewLine + mirrorError);
            }
        }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        using (var gate = new Mutex(false, @"Local\Kvant2A.StartWithMirror"))
        {
            try
            {
                try { if (!gate.WaitOne(0)) return; }
                catch (AbandonedMutexException) { }
                try
                {
                    if (args.Length > 1 || (args.Length == 1 &&
                        !String.Equals(args[0], "--standard", StringComparison.OrdinalIgnoreCase)))
                        throw new ArgumentException("Для обычного запуска укажите --standard. Для запуска без прибора оставьте параметры пустыми.");
                    Run(args.Length == 0);
                }
                finally { gate.ReleaseMutex(); }
            }
            catch (Exception error) { MessageBox.Show(error.Message, "КВАНТ-2А и KvantMirror"); }
        }
    }
}
