using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

internal static class LaunchSafety
{
    // Reference copy supplied with the offline test setup, not a publisher signature.
    internal const string ReferenceClient = "21E86E3F68A8EA3F9E642D9D897CF5A1FC869B4A10117C0DFC486A2894751B32";
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string path);

    internal static void Initialize()
    {
        if (!SetDllDirectory(String.Empty))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    internal static string LocalFile(string path, bool allowMissing = false)
    {
        // Reject device paths, streams and network paths before probing the filesystem.
        if (String.IsNullOrEmpty(path) || path.Length < 4 || path[1] != ':' || path[2] != '\\' ||
            !((path[0] >= 'A' && path[0] <= 'Z') || (path[0] >= 'a' && path[0] <= 'z')) ||
            path.IndexOf(':', 2) >= 0 || path.IndexOf('/') >= 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            throw new IOException("Укажите полный путь на локальном диске.");
        string[] parts = path.Substring(3).Split('\\');
        foreach (string part in parts)
        {
            string name = part.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name == "NUL" || name == "CON" || name == "AUX" || name == "PRN" ||
                (name.Length == 4 && (name.StartsWith("COM") || name.StartsWith("LPT")) && Char.IsDigit(name[3])))
                throw new IOException("Недопустимое имя файла или папки.");
        }
        var root = path.Substring(0, 3);
        if (new DriveInfo(root).DriveType != DriveType.Fixed ||
            !String.Equals(Path.GetFullPath(path), path, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Для автоматического запуска нужен локальный несъёмный диск.");
        string current = root;
        for (int i = 0; i < parts.Length; i++)
        {
            current = Path.Combine(current, parts[i]);
            FileAttributes attributes;
            try { attributes = File.GetAttributes(current); }
            catch (FileNotFoundException) { if (allowMissing && i == parts.Length - 1) return path; throw; }
            if ((attributes & FileAttributes.ReparsePoint) != 0 ||
                ((attributes & FileAttributes.Directory) != 0) != (i < parts.Length - 1))
                throw new IOException("Выберите обычный локальный файл без ссылок в пути.");
        }
        return path;
    }

    internal static string Digest(Stream input)
    {
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "");
    }

    internal static FileStream Verified(string path, string expected)
    {
        var stream = File.Open(LocalFile(path), FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (Digest(stream) != expected)
                throw new InvalidDataException("Проверка файла не пройдена. Запуск остановлен.\n" + path +
                    "\nПроверьте установку и версию программы.");
            return stream;
        }
        catch { stream.Dispose(); throw; }
    }

    internal static Process FindClient(string path)
    {
        int session;
        using (var self = Process.GetCurrentProcess()) session = self.SessionId;
        var candidates = Process.GetProcessesByName("kvant4");
        Process match = null;
        try
        {
            foreach (var proc in candidates)
            {
                if (proc.SessionId != session || proc.HasExited) continue;
                if (match != null || (path != null && !String.Equals(proc.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Запущена другая копия КВАНТ. Оставьте одну программу и проверьте путь.");
                match = proc;
            }
            return match;
        }
        catch { match = null; throw; }
        finally { foreach (var proc in candidates) if (proc != match) proc.Dispose(); }
    }

    internal static Process Start(string path, string arguments = "")
    {
        return Process.Start(new ProcessStartInfo(path, arguments) {
            WorkingDirectory = Path.GetDirectoryName(path), UseShellExecute = false
        });
    }
}
