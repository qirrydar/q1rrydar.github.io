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
        DisplayStatus(found);
    }

    private void DisplayStatus(bool found)
    {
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
            string title = "ДЕМО · Проверка " + Guid.NewGuid().ToString("N");
            test.Text = title;
            try
            {
                test.Show();
                DisplayStatus(HasWindow(title));
                if (detected != true || !Text.Contains("ДЕМО")) return false;
                test.Hide();
                DisplayStatus(HasWindow(title));
                if (detected != false || !Text.Contains("ДЕМО")) return false;
            }
            finally { UpdateStatus(); }
        }
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}
