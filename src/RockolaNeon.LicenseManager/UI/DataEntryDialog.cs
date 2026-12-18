namespace RockolaNeon.LicenseManager.UI;

public sealed record DataEntryOption(string Value, string Text);

public sealed record DataEntryField(string Key, string Label, string DefaultValue = "", bool Multiline = false, IReadOnlyList<DataEntryOption>? Options = null);

public sealed class DataEntryDialog : Form
{
    private readonly Dictionary<string, Control> _inputs = new(StringComparer.OrdinalIgnoreCase);

    private DataEntryDialog(string title, IReadOnlyList<DataEntryField> fields)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(16, 16, 21);
        ForeColor = Color.Gainsboro;
        Font = new Font("Segoe UI", 9.5F);
        Width = 620;
        Height = Math.Min(760, 190 + fields.Sum(x => x.Multiline ? 132 : 76));

        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18) };
        var y = 8;

        foreach (var field in fields)
        {
            var label = new Label
            {
                Text = field.Label,
                Left = 4,
                Top = y,
                Width = 540,
                Height = 22,
                ForeColor = Color.FromArgb(0, 220, 190)
            };
            panel.Controls.Add(label);
            y += 24;

            Control input;
            if (field.Options is { Count: > 0 } options)
            {
                var combo = new ComboBox
                {
                    Height = 30,
                    Width = 540,
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    DisplayMember = nameof(DataEntryOption.Text)
                };
                foreach (var option in options)
                    combo.Items.Add(option);
                if (combo.Items.Count > 0)
                {
                    var defaultIndex = options.ToList().FindIndex(option =>
                        string.Equals(option.Value, field.DefaultValue, StringComparison.Ordinal));
                    combo.SelectedIndex = defaultIndex >= 0 ? defaultIndex : 0;
                }
                input = combo;
            }
            else
            {
                input = field.Multiline
                    ? new TextBox
                    {
                        Multiline = true,
                        ScrollBars = ScrollBars.Vertical,
                        Height = 96,
                        Width = 540,
                        Text = field.DefaultValue
                    }
                    : new TextBox
                    {
                        Height = 30,
                        Width = 540,
                        Text = field.DefaultValue
                    };
            }

            input.Left = 4;
            input.Top = y;
            input.BackColor = Color.FromArgb(29, 29, 37);
            input.ForeColor = Color.White;
            input.Font = new Font("Segoe UI", 10F);
            panel.Controls.Add(input);
            _inputs[field.Key] = input;
            y += field.Multiline ? 112 : 50;
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(12) };
        var cancel = new Button
        {
            Text = "Cancelar",
            DialogResult = DialogResult.Cancel,
            Width = 110,
            Dock = DockStyle.Right,
            FlatStyle = FlatStyle.Flat
        };
        var accept = new Button
        {
            Text = "Guardar",
            DialogResult = DialogResult.OK,
            Width = 110,
            Dock = DockStyle.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0, 110, 100),
            ForeColor = Color.White
        };
        footer.Controls.Add(cancel);
        footer.Controls.Add(accept);
        Controls.Add(panel);
        Controls.Add(footer);
        AcceptButton = accept;
        CancelButton = cancel;
    }

    public static Dictionary<string, string>? Show(
        IWin32Window owner, string title, params DataEntryField[] fields)
    {
        using var dialog = new DataEntryDialog(title, fields);
        if (dialog.ShowDialog(owner) != DialogResult.OK)
            return null;

        return dialog._inputs.ToDictionary(
            pair => pair.Key,
            pair => pair.Value is ComboBox combo
                ? (combo.SelectedItem as DataEntryOption)?.Value ?? ""
                : pair.Value.Text.Trim(),
            StringComparer.OrdinalIgnoreCase);
    }
}
