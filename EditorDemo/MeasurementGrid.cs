using System;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Both Ctrl+C and the copy button call this method. Keep the native HTML for Excel.
internal sealed class MeasurementGrid : DataGridView
{
    private static string Quote(string value)
    {
        if (value == null) return "";
        return value.IndexOfAny(Special) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static readonly char[] Special = { '\t', '\r', '\n', '"' };

    public override DataObject GetClipboardContent()
    {
        var result = base.GetClipboardContent();
        if (result == null || SelectedRows.Count == 0) return result;
        var columns = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToArray();
        var text = new StringBuilder(String.Join("\t", columns.Select(c => Quote(c.HeaderText))));
        foreach (var row in SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index))
        {
            text.Append("\r\n");
            text.Append(String.Join("\t", columns.Select(c => Quote(Convert.ToString(row.Cells[c.Index].Value)))));
        }
        string tsv = text.ToString();
        result.SetData(DataFormats.Text, tsv);
        result.SetData(DataFormats.UnicodeText, tsv);
        return result;
    }
}
