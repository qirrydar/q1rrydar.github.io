using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class EditPrompt : Form
{
    private readonly TextBox value = new TextBox { Dock = DockStyle.Fill };
    private readonly TextBox reason = new TextBox { Dock = DockStyle.Fill };

    public EditPrompt(string title, string initialValue)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(420, initialValue == null ? 105 : 155);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        if (initialValue != null)
        {
            value.Text = initialValue;
            layout.Controls.Add(new Label { Text = "Новое значение", AutoSize = true });
            layout.Controls.Add(value);
        }
        layout.Controls.Add(new Label { Text = "Причина действия", AutoSize = true });
        layout.Controls.Add(reason);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel };
        var confirm = new Button { Text = "Применить", AutoSize = true, Enabled = false };
        reason.TextChanged += delegate { confirm.Enabled = !String.IsNullOrWhiteSpace(reason.Text); };
        confirm.Click += delegate { DialogResult = DialogResult.OK; };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(confirm);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
        AcceptButton = confirm;
        CancelButton = cancel;
        ActiveControl = initialValue == null ? reason : value;
    }

    public string Value { get { return value.Text; } }
    public string Reason { get { return reason.Text; } }
}
