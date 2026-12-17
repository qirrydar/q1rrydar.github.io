using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

// Read only the requested range. Do not start Excel, open files, save, or close the workbook.
internal sealed class ExcelSelection
{
    private readonly Stack<object> references = new Stack<object>();

    private object Get(object owner, string property)
    {
        object value = owner.GetType().InvokeMember(property, BindingFlags.GetProperty, null,
            owner, null, CultureInfo.GetCultureInfo("en-US"));
        if (value != null && Marshal.IsComObject(value)) references.Push(value);
        return value;
    }

    internal static ExportTable Active(bool entireSheet = false)
    {
        object application;
        try { application = Marshal.GetActiveObject("Excel.Application"); }
        catch (COMException)
        {
            throw new InvalidOperationException("Откройте книгу в Excel, выделите диапазон и вернитесь в зеркало. Также можно воспользоваться буфером обмена.");
        }
        try { return new ExcelSelection().Read(application, entireSheet); }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Не удалось прочитать выделение Excel. Выберите прямоугольный диапазон ячеек. " +
                ex.GetBaseException().Message);
        }
        finally { Marshal.ReleaseComObject(application); }
    }

    internal ExportTable Read(object application, bool entireSheet = false)
    {
        try
        {
            var range = entireSheet ? Get(Get(application, "ActiveSheet"), "UsedRange") : Get(application, "Selection");
            if (range == null || (int)Get(Get(range, "Areas"), "Count") != 1)
                throw new InvalidOperationException("Выделите один прямоугольный диапазон в Excel.");
            int height = (int)Get(Get(range, "Rows"), "Count");
            int width = (int)Get(Get(range, "Columns"), "Count");
            if (height < 1 || height > 50000 || width < 4 || width > 256 || height * width > 500000)
                throw new InvalidOperationException("Выделите от 4 до 256 столбцов, до 50 000 строк и до 500 000 ячеек.");
            if (!Object.Equals(Get(range, "HasFormula"), false))
                throw new InvalidOperationException("В диапазоне есть формулы. Скопируйте проверенные значения на отдельный лист и выделите их.");
            object sheet = Get(range, "Worksheet");
            object book = Get(sheet, "Parent");
            var table = new ExportTable { Sheet = Get(book, "Name") + " · " + Get(sheet, "Name"),
                Date1904 = (bool)Get(book, "Date1904") };
            int first = (int)Get(range, "Row");
            // Value2 keeps IEEE double values and dates without display rounding or currency conversion.
            var values = Get(range, "Value2") as object[,];
            if (values == null || values.GetLength(0) != height || values.GetLength(1) != width)
                throw new InvalidOperationException("Размер выделения изменился. Выберите диапазон повторно.");
            for (int i = 0; i < height; i++)
            {
                var line = new ExportLine { Number = first + i, Cells = new string[width] };
                for (int j = 0; j < width; j++)
                {
                    object cell = values[i + values.GetLowerBound(0), j + values.GetLowerBound(1)];
                    if (cell is double)
                    {
                        line.Numeric.Add(j);
                        line.Cells[j] = ((double)cell).ToString("R", CultureInfo.InvariantCulture);
                    }
                    else if (cell == null || cell is string) line.Cells[j] = (string)cell ?? "";
                    else
                    {
                        line.Invalid.Add(j);
                        line.Cells[j] = "[ошибка или логическое значение]";
                    }
                }
                table.Add(line);
            }
            return table;
        }
        finally
        {
            while (references.Count != 0) Marshal.ReleaseComObject(references.Pop());
        }
    }
}
