using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using Kvant.Editor;

// The journal exports the upper grid only. Read the numeric cells of the linked
// grid through the window's normal paint operation, without opening the database.
internal static partial class KvantBridge
{
    [DllImport("user32.dll")] private static extern bool GetScrollInfo(IntPtr w, int bar, [In,Out] int[] info);

    private static int[] ScrollInfo(IntPtr grid, bool singleAllowed = false)
    {
        int[] info = {28, 7, 0, 0, 0, 0, 0};
        if (!GetScrollInfo(grid, 1, info) && !singleAllowed) throw new InvalidOperationException("Не удалось проверить нумерацию КВАНТ.");
        return info;
    }

    private static void GridMessage(int pid, IntPtr grid, int message, int key, int point)
    {
        IntPtr result;
        if (Pid(grid) != pid || SendMessageTimeout(grid, message, new IntPtr(key), new IntPtr(point), 2, 1500, out result) == IntPtr.Zero)
            throw new InvalidOperationException("Таблица КВАНТ не отвечает.");
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr w, out Rectangle bounds);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr w, ref Point point);

    private static Bitmap GridImage(Bitmap frame, IntPtr grid, Rectangle window, Rectangle extent)
    {
        Point p = Point.Empty;
        if (!ClientToScreen(grid,ref p)) throw new FormatException("Не найдено окно таблицы КВАНТ.");
        var area = new Rectangle(p.X-window.X,p.Y-window.Y,Math.Min(1024,extent.Width),extent.Height);
        if (!new Rectangle(Point.Empty,frame.Size).Contains(area))
            throw new FormatException("Изменилось положение таблицы КВАНТ.");
        return frame.Clone(area,frame.PixelFormat);
    }

    private static void PaintJournal(IntPtr form, Bitmap frame, Rectangle window)
    {
        Rectangle current;
        if (!GetWindowRect(form,out current) || current != window)
            throw new FormatException("Не перемещайте окно КВАНТ во время загрузки серий.");
        using (var graphics = Graphics.FromImage(frame))
        {
            IntPtr dc = graphics.GetHdc();
            try
            {
                if (!PrintWindow(form,dc,0)) throw new FormatException("Не удалось прочитать окно КВАНТ.");
            }
            finally { graphics.ReleaseHdc(dc); }
        }
    }

    // Exact column masks, low bit at the top. The upper and lower grids of
    // 2.9.4.2 use different digit heights at 96 DPI. No fuzzy substitutions.
    private static readonly Dictionary<string,char> Digits = new Dictionary<string,char> {
        {"254,257,257,257,254",'0'}, {"2,2,511",'1'}, {"386,321,289,273,270",'2'},
        {"130,257,273,273,238",'3'}, {"96,88,70,511,64",'4'}, {"159,265,265,265,241",'5'},
        {"254,273,273,273,226",'6'}, {"1,449,49,13,3",'7'}, {"238,273,273,273,238",'8'},
        {"142,273,273,273,254",'9'}, {"1,1",'-'}, {"1",'.'}, {"33",':'},
        {"510,513,513,513,510",'0'}, {"2,2,1023",'1'}, {"902,577,545,529,526",'2'},
        {"258,513,529,529,494",'3'}, {"96,80,76,66,1023",'4'}, {"319,529,529,529,481",'5'},
        {"510,545,529,529,482",'6'}, {"1,897,97,25,7",'7'}, {"494,529,529,529,494",'8'},
        {"286,545,545,529,510",'9'}, {"1,1,1,1",'-'}, {"2,1",','}
    };

    // Reuse two short scan lines for the entire import. Preserve exact pixel comparisons.
    internal sealed class CellReader
    {
        private readonly int[] pixels = new int[1024];
        private readonly int[] masks = new int[1024];

        internal string ReadNumberCell(Bitmap image, int left, int right, int y, int height)
        {
            int width = right - left;
            if (left < 0 || width <= 0 || width > pixels.Length || right > image.Width ||
                y < 0 || height < 1 || height > 31 || y > image.Height - height)
                throw new FormatException("Не видна ячейка. Расширьте окно КВАНТ.");
            Array.Clear(masks, 0, width);
            var data = image.LockBits(new Rectangle(left,y,width,height), ImageLockMode.ReadOnly,
                image.PixelFormat == PixelFormat.Format32bppRgb ? PixelFormat.Format32bppRgb : PixelFormat.Format32bppArgb);
            try
            {
                int channels = data.PixelFormat == PixelFormat.Format32bppRgb ? 0xFFFFFF : -1;
                int background = Marshal.ReadInt32(data.Scan0) & channels;
                for (int dy = 0; dy < height; dy++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, dy * data.Stride), pixels, 0, width);
                    for (int x = 0; x < width; x++)
                        if ((pixels[x] & channels) != background) masks[x] |= 1 << dy;
                }
            }
            finally { image.UnlockBits(data); }
            return Decode(width);
        }

        private string Decode(int width)
        {
            var result = new StringBuilder();
            var columns = new List<int>();
            int bits = 0;
            for (int x = 0; x <= width; x++)
            {
                int mask = x == width ? 0 : masks[x];
                if (mask != 0) { columns.Add(mask); bits |= mask; continue; }
                if (columns.Count == 0) continue;
                int shift = 0;
                while (((bits >> shift) & 1) == 0) shift++;
                char digit;
                if (x == width || !Digits.TryGetValue(String.Join(",", columns.Select(v => v >> shift)), out digit))
                    throw new FormatException("Не распознано число. Проверьте ширину столбцов и масштаб КВАНТ.");
                result.Append(digit);
                columns.Clear();
                bits = 0;
            }
            return result.ToString();
        }
    }

    private static int[] Borders(Bitmap image, int minimum)
    {
        var lines = Enumerable.Range(0,image.Width).Where(i => (image.GetPixel(i,0).ToArgb() & 0xFFFFFF) == 0).ToArray();
        if (lines.Length < minimum || lines[0] != 11 || lines[1] < 30 ||
            (image.GetPixel(20,17).ToArgb() & 0xFFFFFF) != 0)
            throw new FormatException("Не распознаны заголовки таблицы. Проверьте вид окна КВАНТ и масштаб 100 %.");
        return lines;
    }

    internal sealed class SeriesReader
    {
        private readonly CellReader cells = new CellReader();
        private readonly List<DateTime> stamps = new List<DateTime>();
        private readonly List<double> means = new List<double>();
        private readonly List<string> ordinals = new List<string>();
        private readonly List<string> series = new List<string>();
        internal int Count { get { return series.Count; } }
        internal int Measurements { get; private set; }

        internal void Capture(int pid, IntPtr form, IntPtr grid, Action<int,int> progress)
        {
            var details = Windows("TDBGrid",form);
            if (Pid(form) != pid || details.Count != 1 || Pid(details[0]) != pid) throw new InvalidOperationException("Не найдена таблица параллельных определений.");
            IntPtr detail = details[0];
            GridMessage(pid,grid,276,6,0); // WM_HSCROLL / SB_LEFT
            GridMessage(pid,grid,277,6,0); // WM_VSCROLL / SB_TOP
            Rectangle top, bottom;
            if (!GetClientRect(grid,out top) || !GetClientRect(detail,out bottom) || top.Width < 280 || bottom.Width < 110 || bottom.Height < 39)
                throw new InvalidOperationException("Разверните дежурную таблицу КВАНТ.");
            var initial = ScrollInfo(grid);
            int page = initial[4], total = initial[3] - page + 1;
            if (page < 1 || total < 1 || total > 49999 || initial[2] != 1 || 18 * (page+1) > top.Height)
                throw new InvalidOperationException("Не удалось проверить размер журнала КВАНТ.");
            Rectangle window;
            if (!GetWindowRect(form,out window)) throw new FormatException("Не найден журнал КВАНТ.");
            using (var frame = new Bitmap(window.Width-window.X,window.Height-window.Y,System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                PaintJournal(form,frame,window);
                int[] col;
                using (var image = GridImage(frame,grid,window,top)) col = Borders(image,6);
                for (int n=1; n<=total; n++)
                {
                    progress(n,total);
                    if (!IsJournal(form) || !IsWindowVisible(detail) || !IsWindowVisible(grid) ||
                        Pid(form) != pid || Pid(grid) != pid || Pid(detail) != pid || MenuFor(pid) != IntPtr.Zero)
                        throw new InvalidOperationException("КВАНТ переключён на другое окно.");
                    if (n > page) GridMessage(pid,grid,277,1,0); // SB_LINEDOWN
                    int y = 18 * Math.Min(page,n);
                    int point = ((col[0]+col[1])/2) + ((y+8) << 16);
                    // Delphi refreshes the linked grid on a mouse click, not on scrolling alone.
                    GridMessage(pid,grid,513,1,point);
                    GridMessage(pid,grid,514,0,point);
                    var state = ScrollInfo(grid);
                    if (state[5] != n || state[3] != initial[3] || state[4] != page)
                        throw new FormatException("Изменились позиция или размер журнала.");
                    PaintJournal(form,frame,window);
                    using(var lower = GridImage(frame,detail,window,bottom))
                    using(var main = GridImage(frame,grid,window,top))
                    try
                    {
                        Func<int,string> cell = i => cells.ReadNumberCell(main,col[i]+1,col[i+1],y,17);
                        string day = cell(0), time = cell(1);
                        if (day == "" || time == "") throw new FormatException("Нет даты или времени.");
                        DateTime date = (DateTime)MirrorSource.ParseDate(day,time);
                        double mean = JournalMath.Number(cell(4));
                        int[] numbers;
                        var values = ReadDetail(lower,ScrollInfo(detail,true),out numbers);
                        if (ScrollInfo(grid)[5] != n) throw new FormatException("Строка изменилась во время чтения.");
                        Record(date,mean,values,numbers);
                    }
                    catch (FormatException error) { throw new FormatException("Строка КВАНТ " + n + ". " + error.Message); }
                }
            }
        }

        private double[] ReadDetail(Bitmap lower, int[] info, out int[] numbers)
        {
            int[] col = Borders(lower,3);
            int count = info[4] == 0 ? 1 : info[3] - info[4] + 1;
            if (count < 1 || count > (lower.Height - 18)/21 || (info[4] != 0 && info[5] != 1))
                throw new FormatException("Серия видна не полностью. Увеличьте высоту таблицы определений.");
            if (info[4] == 0 && (lower.Height < 60 || cells.ReadNumberCell(lower,col[0]+1,col[1],39,20) != ""))
                throw new FormatException("Не удалось проверить длину серии.");
            numbers = new int[count];
            var values = new double[count];
            for (int j=0; j<count; j++)
            {
                int y = 18 + j*21;
                int ordinal;
                if (!Int32.TryParse(cells.ReadNumberCell(lower,col[0]+1,col[1],y,20),out ordinal))
                    throw new FormatException("Неверная нумерация определений.");
                numbers[j] = ordinal;
                values[j] = JournalMath.Number(cells.ReadNumberCell(lower,col[1]+1,col[2],y,20));
            }
            return values;
        }

        internal void Record(DateTime stamp, double mean, double[] values, int[] numbers)
        {
            if (numbers.Length != values.Length || numbers.Where((v,i) => v <= (i == 0 ? 0 : numbers[i-1])).Any())
                throw new FormatException("Неверная нумерация определений.");
            // Concentrations in the two grids are rounded separately (up to five significant digits).
            double step = Math.Pow(10, Math.Max(-4, Math.Floor(Math.Log10(Math.Abs(mean))) - 4));
            if (values.Length == 0 || Math.Abs(values.Average()-mean) > step + 1e-12)
                throw new FormatException("Среднее серии не согласуется с концентрацией в образце.");
            stamps.Add(stamp);
            means.Add(mean);
            series.Add(JournalMath.Encode(values));
            ordinals.Add(numbers.SequenceEqual(Enumerable.Range(1,values.Length)) ? null : String.Join(";",numbers));
            Measurements += values.Length;
        }

        internal void Attach(IList<Measurement> rows, ref string[] supplied)
        {
            if (rows.Count != Count || Count == 0)
                throw new FormatException("Число серий и строк Excel различается. Повторите выгрузку.");
            for (int i=0;i<Count;i++)
                if (rows[i].Timestamp != stamps[i] || !Equals(rows[i].Get("Conc"),means[i]))
                    throw new FormatException("Строка " + (i+1) + " в Excel не совпала с журналом. Данные не изменены.");
            // Add details after the existing ten-field source key has been generated.
            // Never replace Excel's unmodified mean or deviations with rounded screen values.
            if (supplied.Contains("Replicates")) return;
            supplied = supplied.Concat(new[] { "Replicates", "ReplicateNumbers" }).ToArray();
            for (int i=0;i<Count;i++)
                rows[i] = rows[i].WithValue("Replicates",series[i]).WithValue("ReplicateNumbers",ordinals[i]);
        }
    }
}
