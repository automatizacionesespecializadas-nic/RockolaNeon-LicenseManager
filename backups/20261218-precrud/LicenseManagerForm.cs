// Backup before CRUD implementation. Original file: src/RockolaNeon.LicenseManager/UI/LicenseManagerForm.cs
// Backup date: 2026-12-18 (Nicaragua)

using RockolaNeon.LicenseManager.Data;

namespace RockolaNeon.LicenseManager.UI;

public sealed class LicenseManagerForm : Form
{
    private readonly LicenseDatabase _database;

    public LicenseManagerForm(LicenseDatabase database)
    {
        _database = database;

        Text = "RockolaNeon License Manager";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1080, 680);
        Size = new Size(1240, 800);
        BackColor = Color.FromArgb(13, 13, 17);
        ForeColor = Color.Gainsboro;
        Font = new Font("Segoe UI", 10F);

        BuildInterface();
    }

    private void BuildInterface()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = Color.FromArgb(20, 20, 27),
            Padding = new Padding(24, 14, 24, 10)
        };

        var title = new Label
        {
            Text = "ROCKONOLA NEON  |  LICENSE MANAGER",
            Dock = DockStyle.Top,
            Height = 32,
            Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(0, 220, 190)
        };

        var subtitle = new Label
        {
            Text = "Administración de clientes, equipos, licencias y renovaciones",
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = Color.Silver
        };

        header.Controls.Add(subtitle);
        header.Controls.Add(title);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(18, 8),
            Font = new Font("Segoe UI", 10F)
        };

        AddTab(tabs, "Clientes", "Registro y datos de clientes.");
        AddTab(tabs, "Equipos", "Equipos registrados y huellas de hardware.");
        AddTab(tabs, "Solicitudes", "Solicitudes de activación recibidas desde el cliente.");
        AddTab(tabs, "Licencias", "Emisión, vigencia, estado y renovación de licencias.");
        AddTab(tabs, "Pagos", "Control de mensualidades y pagos.");
        AddTab(tabs, "Reposiciones", "Historial de reemplazo de equipos y licencias.");

        var footer = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            Padding = new Padding(16, 7, 8, 4),
            ForeColor = Color.Gray,
            Text = $"Base independiente: {_database.DatabasePath}",
            AutoEllipsis = true
        };

        Controls.Add(tabs);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private static void AddTab(TabControl tabs, string name, string description)
    {
        var page = new TabPage(name)
        {
            BackColor = Color.FromArgb(16, 16, 21),
            ForeColor = Color.Gainsboro,
            Padding = new Padding(18)
        };

        var label = new Label
        {
            Dock = DockStyle.Top,
            Height = 48,
            Text = description,
            ForeColor = Color.Silver,
            Font = new Font("Segoe UI", 11F)
        };

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.FromArgb(20, 20, 26),
            BorderStyle = BorderStyle.None,
            GridColor = Color.FromArgb(48, 48, 58),
            EnableHeadersVisualStyles = false,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(30, 30, 39),
                ForeColor = Color.FromArgb(0, 220, 190),
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold)
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(20, 20, 26),
                ForeColor = Color.Gainsboro,
                SelectionBackColor = Color.FromArgb(0, 95, 88),
                SelectionForeColor = Color.White
            },
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            ReadOnly = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        page.Controls.Add(grid);
        page.Controls.Add(label);
        tabs.TabPages.Add(page);
    }
}
