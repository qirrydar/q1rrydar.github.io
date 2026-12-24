using System;
using System.Linq;
using System.Text;
using Kvant.Editor;
using System.Windows.Forms;

// Both Ctrl+C and the copy button call this method. Keep the native HTML for Excel.
internal sealed class MeasurementGrid : DataGridView
{
    internal MeasurementGrid() { DoubleBuffered = true; }

    // The view holds references to immutable measurements, not one cell array per row.
    internal readonly System.Collections.Generic.List<Measurement> Records =
        new System.Collections.Generic.List<Measurement>();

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
        var columns = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible || c.Name == "Origin" || c.Name == "State")
            .OrderBy(c => c.DisplayIndex).ToArray();
        var rows = SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index).ToArray();
        bool series = VirtualMode && rows.Any(r => Records[r.Index].Get("Replicates") != null);
        var text = new StringBuilder(String.Join("\t", columns.Select(c => Quote(c.HeaderText))));
        if (series) text.Append("\tПараллельные определения");
        foreach (var row in rows)
        {
            text.Append("\r\n");
            text.Append(String.Join("\t", columns.Select(c => Quote(Convert.ToString(row.Cells[c.Index].Value)))));
            if (series) text.Append("\t").Append(Quote((string)Records[row.Index].Get("Replicates")));
        }
        string tsv = text.ToString();
        result.SetData(DataFormats.Text, tsv);
        result.SetData(DataFormats.UnicodeText, tsv);
        return result;
    }
}
