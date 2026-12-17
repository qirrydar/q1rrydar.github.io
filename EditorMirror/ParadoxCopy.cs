using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Kvant.Editor;

// FreeMeasures only. No driver, index or lock file is created by the offline reader.
internal sealed class ParadoxCopy
{
    internal static readonly string[] Names = { "ID", "DT", "Element", "Method", "MethodicName", "KalibrName",
        "Conc", "Razm", "Name", "Peak", "SKO", "BCorrect", "ProbopodID", "ProbaConc", "ProbaRazm",
        "ProbaSKO", "IsBlank", "UseBlankSamples" };
    private static readonly byte[] Types = { 22,4,21,8,1,2,1,50,1,50,1,50,6,8,1,10,1,50,3,2,6,8,9,1,4,4,6,8,1,10,6,8,9,1,9,1 };

    internal static int Width(int number) { return Types[number * 2 - 1]; }
    private const int Block = 2048, Record = 275;
    private readonly byte[] header;
    internal readonly uint Count;
    internal readonly bool Protected;
    internal readonly int CodePage;

    private ParadoxCopy(Stream stream)
    {
        header = ReadBlock(stream);
        Check((header[57] == 11 || header[57] == 12) && U16(header, 33) == Names.Length,
            "Нужна таблица FreeMeasures.DB с 18 полями.");
        for (int i = 0; i < Types.Length; i++)
            Check(header[120 + i] == Types[i], "Изменились типы полей FreeMeasures.DB.");
        int pos = header[57] == 12 ? 493 : 311;
        foreach (string name in Names)
        {
            Check(String.Equals(Encoding.ASCII.GetString(header, pos, name.Length + 1), name + "\0",
                StringComparison.OrdinalIgnoreCase), "Отличается поле " + name + ".");
            pos += name.Length + 1;
        }
        Count = BitConverter.ToUInt32(header, 6);
        CodePage = U16(header, 106);
        uint marker = BitConverter.ToUInt32(header, 37);
        Protected = (marker == 0xFF00FF00 ? BitConverter.ToUInt32(header, 92) : marker) != 0;
    }

    private static int U16(byte[] data, int index) { return BitConverter.ToUInt16(data, index); }

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidDataException(description);
    }

    private static byte[] ReadBlock(Stream input)
    {
        var buffer = new byte[Block];
        int n = 0;
        while (n < Block)
        {
            int read = input.Read(buffer, n, Block - n);
            Check(read > 0, "Неполный блок FreeMeasures.DB.");
            n += read;
        }
        return buffer;
    }

    internal static ParadoxCopy Inspect(string path)
    {
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            return new ParadoxCopy(stream);
    }

    private static object Number(byte[] block, int offset)
    {
        ulong raw = 0;
        for (int i = 0; i < 8; i++) raw = (raw << 8) | block[offset + i];
        if (raw == 0) return null;
        const ulong sign = 1UL << 63;
        ulong bits = (raw & sign) == 0 ? ~raw : raw ^ sign;
        double value = BitConverter.Int64BitsToDouble(unchecked((long)bits));
        Check(!Double.IsNaN(value) && !Double.IsInfinity(value), "Повреждено число FreeMeasures.DB.");
        return value;
    }

    private static Measurement Decode(byte[] block, int offset, Encoding encoding)
    {
        int id = ((block[offset] ^ 128) << 24) | (block[offset+1] << 16) | (block[offset+2] << 8) | block[offset+3];
        Check(id > 0, "Неверный ID в FreeMeasures.DB.");
        var fields = new Dictionary<string, object>();
        for (int n = 1; n <= Names.Length; offset += Width(n), n++)
        {
            object value;
            switch (n)
            {
                case 2:
                    value = Number(block, offset);
                    if (value != null)
                    {
                        double ms = (double)value;
                        Check(ms == Math.Truncate(ms) && ms >= 86400000 && ms < 315537984000000,
                            "Повреждена дата FreeMeasures.DB.");
                        value = new DateTime(checked(((long)ms - 86400000) * TimeSpan.TicksPerMillisecond));
                    }
                    break;
                case 7: case 11: case 14:
                    value = Number(block, offset);
                    break;
                case 3: case 8: case 9: case 15:
                    int size = Width(n);
                    while (size > 0 && block[offset + size - 1] == 0) size--;
                    Check(Array.IndexOf(block, (byte)0, offset, size) < 0, "Повреждена строка FreeMeasures.DB.");
                    value = size == 0 ? null : encoding.GetString(block, offset, size);
                    break;
                default: continue;
            }
            fields.Add(Names[n-1], value);
        }
        fields.Add("RSKO", null);
        fields.Add(MirrorSource.SourceKey, "id:" + id.ToString(CultureInfo.InvariantCulture));
        return new Measurement(id, fields);
    }

    internal static List<Measurement> Read(string path, int codePage)
    {
        using (var input = File.OpenRead(path))
            return Read(input, codePage);
    }

    internal static List<Measurement> Read(Stream input, int codePage)
    {
        var table = new ParadoxCopy(input);
        if (table.Protected) throw new UnauthorizedAccessException("Защищённая таблица. Используйте BDE или экспорт КВАНТ.");
        byte[] h = table.header;
        Check(U16(h, 0) == Record && U16(h, 2) == Block && h[4] == 0 && h[5] == 2 && U16(h, 35) == 1,
            "Эта структура блоков не поддерживается. Используйте BDE.");
        int used = U16(h, 10), allocated = U16(h, 12), current = U16(h, 14), previous = 0;
        Check(input.Length == Block * (1 + allocated) && table.Count <= 50000 && used <= allocated,
            "Размер файла или количество записей вне допустимых пределов.");
        var encoding = Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        var visited = new HashSet<int>();
        var rows = new List<Measurement>();
        while (current != 0)
        {
            Check(current <= allocated && visited.Add(current), "Нарушена цепочка блоков FreeMeasures.DB.");
            input.Position = current * Block;
            byte[] data = ReadBlock(input);
            int end = BitConverter.ToInt16(data, 4);
            Check(U16(data, 2) == previous && end % Record == 0 && end >= -Record && end <= Record * 6,
                "Повреждён заголовок блока FreeMeasures.DB.");
            for (int pos = 6; pos <= 6 + end; pos += Record)
            {
                var row = Decode(data, pos, encoding);
                Check(rows.Count < table.Count && (rows.Count == 0 || row.Id > rows[rows.Count - 1].Id),
                    "Нарушен порядок ID или количество записей.");
                rows.Add(row);
            }
            previous = current;
            current = U16(data, 0);
        }
        Check(rows.Count == table.Count && visited.Count == used && previous == U16(h, 16),
            "Счётчики записей и блоков расходятся. Импорт остановлен.");
        return rows;
    }
}
