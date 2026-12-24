using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The original uses the Windows raster face. GDI+ substitutes a different font for it.
internal sealed class JournalLettering : IDisposable
{
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)]
    private static extern IntPtr CreateFont(int height,int width,int angle,int orientation,int weight,
        uint italic,uint underline,uint strike,uint charset,uint output,uint clip,uint quality,uint pitch,string face);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern int SaveDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool RestoreDC(IntPtr dc,int level);
    [DllImport("gdi32.dll")] private static extern int IntersectClipRect(IntPtr dc,int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr dc,int mode);
    [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr dc,int color);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    private static extern int DrawText(IntPtr dc,string value,int count,ref Rectangle bounds,int flags);

    private readonly IntPtr small = CreateFont(-11,0,0,0,400,0,0,0,204,0,0,3,0,"MS Sans Serif");
    private readonly IntPtr large = CreateFont(-13,0,0,0,400,0,0,0,204,0,0,3,0,"MS Sans Serif");

    internal void Draw(Graphics g, string text, Rectangle area, Color color, bool detail, bool center, int leftClip = 0)
    {
        if (String.IsNullOrEmpty(text)) return;
        IntPtr dc = g.GetHdc();
        int level = SaveDC(dc);
        try
        {
            if (level == 0) return;
            IntersectClipRect(dc,Math.Max(area.Left,leftClip),area.Top,area.Right,area.Bottom);
            SelectObject(dc,detail ? large : small);
            SetBkMode(dc,1);
            SetTextColor(dc,ColorTranslator.ToWin32(color));
            var bounds = new Rectangle(area.Left,area.Top,area.Right,area.Bottom);
            DrawText(dc,text,text.Length,ref bounds,0x824 | (center ? 1 : 0));
        }
        finally { if (level != 0) RestoreDC(dc,level); g.ReleaseHdc(dc); }
    }

    public void Dispose()
    {
        DeleteObject(small);
        DeleteObject(large);
    }
}

internal sealed partial class DemoWindow
{
    private JournalLettering lettering;
    private void PaintJournalCell(object sender, DataGridViewCellPaintingEventArgs e)
    {
        var table = (DataGridView)sender;
        var bounds = e.CellBounds;
        if (e.RowIndex < 0 || e.ColumnIndex < 0)
        {
            e.Graphics.FillRectangle(SystemBrushes.Control,bounds);
            ControlPaint.DrawBorder3D(e.Graphics,bounds,Border3DStyle.Raised);
            if (e.ColumnIndex >= 0)
            {
                bounds.Inflate(-2,0);
                lettering.Draw(e.Graphics,Convert.ToString(e.FormattedValue),bounds,SystemColors.ControlText,false,false,table.RowHeadersWidth+1);
            }
            else if (e.RowIndex >= 0 && table.CurrentCell != null && table.CurrentCell.RowIndex == e.RowIndex)
            {
                int x = bounds.Left + 3, y = bounds.Top + bounds.Height / 2;
                e.Graphics.FillPolygon(SystemBrushes.ControlText,new[] {new Point(x,y-5),new Point(x+5,y),new Point(x,y+5)});
            }
        }
        else
        {
            e.PaintBackground(e.ClipBounds,true);
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            bounds.Inflate(-1,-1);
            lettering.Draw(e.Graphics,Convert.ToString(e.FormattedValue),bounds,
                selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor,table == series,false,table.RowHeadersWidth+1);
        }
        e.Handled = true;
    }

    private void StyleButton(Button button, bool detail)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.Paint += delegate(object sender,PaintEventArgs e) {
            var bounds = button.ClientRectangle;
            bool down = button.Capture && (Control.MouseButtons & MouseButtons.Left) != 0;
            ControlPaint.DrawButton(e.Graphics,bounds,down ? ButtonState.Pushed : ButtonState.Normal);
            if (down) bounds.Offset(1,1);
            bool view = button.Text == "Вид ▾";
            lettering.Draw(e.Graphics,view ? "Вид   " : button.Text,bounds,
                button.Enabled ? SystemColors.ControlText : SystemColors.GrayText,detail,true);
            if (view)
            {
                int x = bounds.Left + bounds.Width / 2 + 9, y = bounds.Top + bounds.Height / 2;
                e.Graphics.FillPolygon(SystemBrushes.ControlText,new[] {new Point(x,y-1),new Point(x+7,y-1),new Point(x+3,y+3)});
            }
            if (button.Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(bounds,-4,-4));
        };
    }
}
