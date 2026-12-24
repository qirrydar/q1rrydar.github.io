using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kvant.Editor;

internal static class JournalMath
{
    internal static double Number(string value)
    {
        object parsed = MirrorSource.ParseNumber(value);
        if (parsed == null) throw new FormatException("Введите число.");
        return (double)parsed;
    }

    private static double Finite(double value)
    {
        if (Double.IsNaN(value) || Double.IsInfinity(value))
            throw new FormatException("Результат вне диапазона чисел. Проверьте концентрации и коэффициенты.");
        return value;
    }

    internal static double[] Decode(string text)
    {
        if (String.IsNullOrWhiteSpace(text)) return new double[0];
        return text.Trim().Replace("\r\n", "\n").Split(';','\n','\r','\t').Select(Number).ToArray();
    }

    internal static double[] ClipboardValues(string text)
    {
        if (String.IsNullOrWhiteSpace(text)) return new double[0];
        var lines = text.TrimEnd('\r', '\n').Replace("\r\n", "\n").Replace('\r','\n').Split('\n');
        if (text.IndexOf('\t') < 0)
        {
            if (lines[0].Trim().Equals("Концентрация", StringComparison.OrdinalIgnoreCase))
                return lines.Skip(1).Select(Number).ToArray();
            return Decode(text);
        }
        // Never flatten a table of ordinals and concentrations into a single series.
        string[] header = lines[0].Split('\t');
        bool numbered = header.Length == 2 && (header[0].Trim().ToUpperInvariant() == "N" || header[0].Trim() == "№") &&
            header[1].Trim().Equals("Концентрация", StringComparison.OrdinalIgnoreCase);
        int start = numbered ? 1 : 0;
        var values = new List<double>();
        for (int i = start; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            int ordinal;
            if (cells.Length != 2 || !Int32.TryParse(cells[0], out ordinal) || ordinal != i - start + 1 ||
                (!numbered && lines.Length == 1))
                throw new FormatException("Скопируйте один столбец концентраций или таблицу «N» и «Концентрация» с нумерацией от 1.");
            values.Add(Number(cells[1]));
        }
        return values.ToArray();
    }

    internal static string Encode(IEnumerable<double> values)
    {
        string encoded = String.Join(";", values.Select(x => Finite(x).ToString("R", CultureInfo.InvariantCulture)));
        return encoded.Length == 0 ? null : encoded;
    }

    // Sample standard deviation (n - 1). Scale first to avoid squaring huge or tiny concentrations.
    internal static Measurement Series(Measurement row, double[] values)
    {
        string encoded = Encode(values);
        if (!Equals(row.Get("Replicates"),encoded)) row = row.WithValue("ReplicateNumbers",null);
        row = row.WithValue("Replicates", encoded).WithValue("ManualResult", null);
        return Prepare(Summary(row,values));
    }

    internal static Measurement Summary(Measurement row, double[] values)
    {
        double? mean, deviation, relative;
        Statistics(values, out mean, out deviation, out relative);
        return row.WithValue("Conc", mean).WithValue("SKO", deviation).WithValue("RSKO", relative);
    }

    internal static void Statistics(double[] values, out double? mean, out double? deviation, out double? relative)
    {
        mean = deviation = relative = null;
        if (values.Length != 0)
        {
            double scale = values.Max(x => Math.Abs(x));
            if (scale == 0) scale = 1;
            double m = 0, sum = 0;
            for (int i = 0; i < values.Length; i++)
            {
                double x = values[i] / scale;
                double delta = x - m;
                m += delta / (i + 1);
                sum += delta * (x - m);
            }
            mean = Finite(m * scale);
            if (values.Length > 1)
            {
                double s = Math.Sqrt(Math.Max(0, sum) / (values.Length - 1));
                deviation = Finite(s * scale);
                if (m != 0) relative = Finite(100 * s / Math.Abs(m));
            }
        }
    }

    internal static Measurement RememberSample(Measurement row)
    {
        return row.Get("SampleStored") != null ? row : row.WithValue("SampleStored", true)
            .WithValue("StoredConc", row.Get("ProbaConc")).WithValue("StoredUnit", row.Get("ProbaRazm"));
    }

    internal static Measurement Prepare(Measurement row)
    {
        if (row.Get("Amount") == null && row.Get("BlankConc") == null)
            return row.Get("SampleStored") == null ? row : row.WithValue("ProbaConc", row.Get("StoredConc"))
                .WithValue("ProbaRazm", row.Get("StoredUnit")).WithValue("SampleStored", null)
                .WithValue("StoredConc", null).WithValue("StoredUnit", null);
        double amount = (double)(row.Get("Amount") ?? 1d);
        double volume = (double)(row.Get("Volume") ?? 1d);
        double dilution = (double)(row.Get("Dilution") ?? 1d);
        if (!(amount > 0 && volume > 0 && dilution > 0))
            throw new FormatException("Количество, объём и коэффициент должны быть больше нуля.");
        double? concentration = (double?)row.Get("Conc");
        double blank = (double)(row.Get("BlankConc") ?? 0d);
        object result = concentration.HasValue ? (object)Finite((concentration.Value - blank) * (volume / amount) * dilution) : null;
        string unit = (string)row.Get("Razm") ?? "";
        if ((string)row.Get("AmountUnit") == "г")
        {
            if (unit.EndsWith("/л", StringComparison.OrdinalIgnoreCase)) unit = unit.Substring(0, unit.Length - 2) + "/кг";
            else if (unit.EndsWith("/l", StringComparison.OrdinalIgnoreCase)) unit = unit.Substring(0, unit.Length - 2) + "/kg";
            else throw new FormatException("Для навески в граммах нужна концентрация на литр, например мг/л.");
        }
        return row.WithValue("ProbaConc", result).WithValue("ProbaRazm", unit);
    }
}
