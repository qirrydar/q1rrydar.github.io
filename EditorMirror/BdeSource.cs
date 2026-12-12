using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Kvant.Editor;

internal sealed class BdeSource : IDisposable
{
    private const string Library = "IDAPI32.DLL";
    private const int ReadOnlyMode = 1, SharedMode = 0, FieldTranslation = 2;
    private const ushort EndOfTable = 0x2202;

    [DllImport(Library)] private static extern ushort DbiInitFn(ushort version, IntPtr env);
    [DllImport(Library)] private static extern ushort DbiExit();
    [DllImport(Library)] private static extern ushort DbiAddPassword(string password);
    [DllImport(Library)] private static extern ushort DbiOpenDatabase(string name, string driver,
        int mode, int share, string password, ushort options, IntPtr descriptors, IntPtr parameters, out IntPtr database);
    [DllImport(Library)] private static extern ushort DbiCloseDatabase(ref IntPtr database);
    [DllImport(Library)] private static extern ushort DbiSetDirectory(IntPtr database, string directory);
    [DllImport(Library)] private static extern ushort DbiOpenTable(IntPtr database, string table, string driver,
        string index, string tag, ushort indexId, int mode, int share, int translation, int unidirectional,
        IntPtr parameters, out IntPtr cursor);
    [DllImport(Library)] private static extern ushort DbiCloseCursor(ref IntPtr cursor);
    [DllImport(Library)] private static extern ushort DbiSetToBegin(IntPtr cursor);
    [DllImport(Library)] private static extern ushort DbiGetNextRecord(IntPtr cursor, int lockType,
        [Out] byte[] record, IntPtr properties);
    [DllImport(Library)] private static extern ushort DbiGetField(IntPtr cursor, ushort field,
        byte[] record, [Out] byte[] value, out int blank);
    [DllImport(Library)] private static extern ushort DbiTimeStampDecode(double stamp, out int date, out int time);
    [DllImport(Library)] private static extern ushort DbiDateDecode(int date, out ushort month, out ushort day, out short year);
    [DllImport(Library)] private static extern ushort DbiGetErrorString(ushort code, StringBuilder message);

    private IntPtr database;
    private bool initialized;
    private readonly string tablePath;
    private readonly byte[] record = new byte[65536];
    private readonly byte[] value = new byte[65536];
    private static readonly string[] Names = { "ID", "DT", "Element", "Method", "MethodicName", "KalibrName",
        "Conc", "Razm", "Name", "Peak", "SKO", "BCorrect", "ProbopodID", "ProbaConc", "ProbaRazm",
        "ProbaSKO", "IsBlank", "UseBlankSamples" };
    private static readonly byte[] Types = { 22,4,21,8,1,2,1,50,1,50,1,50,6,8,1,10,1,50,3,2,6,8,9,1,4,4,6,8,1,10,6,8,9,1,9,1 };

    private static void Check(ushort code)
    {
        if (code == 0) return;
        if (code == 0x2902) throw new UnauthorizedAccessException("BDE требует пароль таблицы FreeMeasures.DB (0x2902).");
        var message = new StringBuilder(1024);
        DbiGetErrorString(code, message);
        throw new IOException("BDE 0x" + code.ToString("X4") + " " + message);
    }

    private void CheckSchema()
    {
        using (var stream = new FileStream(tablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new BinaryReader(stream))
        {
            byte[] header = reader.ReadBytes(0x78);
            if (header.Length != 0x78 || (header[0x39] != 12 && header[0x39] != 11) || BitConverter.ToUInt16(header, 0x21) != Names.Length)
                throw new InvalidDataException("Ожидалась таблица Paradox FreeMeasures.DB с 18 полями.");
            foreach (byte expected in Types)
                if (reader.ReadByte() != expected) throw new InvalidDataException("Типы полей FreeMeasures.DB отличаются.");
            stream.Position = 0x78 + 6 * Names.Length + 4 + (header[0x39] == 12 ? 261 : 79);
            foreach (string name in Names)
                if (!String.Equals(Encoding.ASCII.GetString(reader.ReadBytes(name.Length + 1)), name + "\0", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Отличается поле " + name + " в FreeMeasures.DB.");
        }
    }

    internal BdeSource(string path, string password)
    {
        tablePath = Path.GetFullPath(path);
        if (!String.Equals(Path.GetFileName(tablePath), "FreeMeasures.DB", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Выберите FreeMeasures.DB.");
        CheckSchema();
        try
        {
            if (!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Library)))
                throw new FileNotFoundException("Запустите KvantMirror.exe из папки КВАНТ с IDAPI32.DLL.");
            Check(DbiInitFn(500, IntPtr.Zero));
            initialized = true;
            if (!String.IsNullOrEmpty(password)) Check(DbiAddPassword(password));
            Check(DbiOpenDatabase(null, null, ReadOnlyMode, SharedMode, null, 0, IntPtr.Zero, IntPtr.Zero, out database));
            string directory = Path.GetDirectoryName(tablePath);
            if (String.Equals(directory, Environment.CurrentDirectory, StringComparison.OrdinalIgnoreCase)) directory = ".";
            else if (String.Equals(directory, Path.Combine(Environment.CurrentDirectory, "Database"), StringComparison.OrdinalIgnoreCase))
                directory = @".\Database";
            Check(DbiSetDirectory(database, directory));
        }
        catch { Dispose(); throw; }
    }

    private object Field(IntPtr cursor, ushort number)
    {
        int blank;
        Check(DbiGetField(cursor, number, record, value, out blank));
        if (blank != 0) return null;
        switch (number)
        {
            case 1: return BitConverter.ToInt32(value, 0);
            case 2:
                int date, time;
                ushort month, day;
                short year;
                Check(DbiTimeStampDecode(BitConverter.ToDouble(value, 0), out date, out time));
                Check(DbiDateDecode(date, out month, out day, out year));
                return new DateTime(year, month, day).AddMilliseconds(time);
            case 7: case 11: case 14: return BitConverter.ToDouble(value, 0);
            default:
                int size = Types[number * 2 - 1];
                int end = Array.IndexOf(value, (byte)0, 0, size + 1);
                return Encoding.Default.GetString(value, 0, end < 0 ? size : end);
        }
    }

    internal List<Measurement> Read()
    {
        CheckSchema();
        IntPtr cursor;
        Check(DbiOpenTable(database, "FreeMeasures.DB", "PARADOX", null, null, 0,
            ReadOnlyMode, SharedMode, FieldTranslation, 0, IntPtr.Zero, out cursor));
        try
        {
            Check(DbiSetToBegin(cursor));
            var rows = new List<Measurement>();
            var ids = new HashSet<int>();
            while (true)
            {
                ushort result = DbiGetNextRecord(cursor, 0, record, IntPtr.Zero);
                if (result == EndOfTable) return rows;
                Check(result);
                int id = (int)(Field(cursor, 1) ?? 0);
                if (id <= 0 || !ids.Add(id)) throw new InvalidDataException("Проверьте ID в FreeMeasures.DB.");
                var data = new Dictionary<string, object>();
                foreach (ushort number in new ushort[] { 2, 3, 7, 8, 9, 11, 14, 15 })
                    data.Add(Names[number - 1], Field(cursor, number));
                data.Add("RSKO", null);
                data.Add(MirrorSource.SourceKey, "id:" + id.ToString(CultureInfo.InvariantCulture));
                rows.Add(new Measurement(id, data));
            }
        }
        finally { DbiCloseCursor(ref cursor); }
    }

    public void Dispose()
    {
        if (database != IntPtr.Zero) DbiCloseDatabase(ref database);
        if (initialized) DbiExit();
        initialized = false;
        database = IntPtr.Zero;
    }
}




