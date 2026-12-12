using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class TableIndicator : Label
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string title);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    private readonly Timer timer = new Timer { Interval = 200 };
    private bool? detected;

    public TableIndicator()
    {
        Dock = DockStyle.Top;
        Height = 32;
        Padding = new Padding(10, 0, 0, 0);
        TextAlign = ContentAlignment.MiddleLeft;
        ForeColor = Color.White;
        timer.Tick += delegate { UpdateStatus(); };
        UpdateStatus();
        timer.Start();
    }

    private static bool HasWindow(string title)
    {
        IntPtr window = FindWindow(null, title);
        return window != IntPtr.Zero && IsWindowVisible(window);
    }

    private void UpdateStatus()
    {
        bool found = HasWindow("Дежурная таблица") || HasWindow("Дежурные таблицы") ||
            HasWindow("дежурная таблица") || HasWindow("дежурные таблицы");
        if (detected == found) return;
        detected = found;
        BackColor = found ? Color.Teal : Color.FromArgb(49, 69, 96);
        Text = "ДЕМО    |    Учебные данные    |    " +
            (found ? "Окно дежурной таблицы обнаружено" : "Ожидание окна дежурной таблицы");
    }

    internal bool CheckDetection()
    {
        using (var test = new Form { ShowInTaskbar = false, Size = new Size(300, 100) })
        {
            foreach (string title in new[] { "Дежурная таблица", "дежурные таблицы" })
            {
                test.Text = title;
                test.Show();
                UpdateStatus();
                if (detected != true) throw new Exception("Missing window: " + title + " " + test.Handle + " " + FindWindow(null, title));
                test.Hide();
                UpdateStatus();
                if (detected != false) throw new Exception("Still detected: " + title);
            }
        }
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}
