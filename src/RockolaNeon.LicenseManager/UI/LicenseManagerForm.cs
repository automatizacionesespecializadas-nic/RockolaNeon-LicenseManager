using System.Globalization;
using RockolaNeon.LicenseManager.Data;
using RockolaNeon.LicenseManager.Models;
using RockolaNeon.LicenseManager.Services;

namespace RockolaNeon.LicenseManager.UI;

public sealed class LicenseManagerForm : Form
{
    private readonly LicenseDatabase _database;
    private readonly LicenseManagementService _management;
    private readonly LicenseQueryService _queries;
    private readonly Dictionary<string, DataGridView> _grids = new(StringComparer.OrdinalIgnoreCase);
    private bool _gridDataErrorShown;

    public LicenseManagerForm(
        LicenseDatabase database,
        LicenseManagementService management,
        LicenseQueryService queries)
    {
        _database = database;
        _management = management;
        _queries = queries;

        Text = "RockolaNeon License Manager";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1080, 680);
        Size = new Size(1320, 820);
        BackColor = Color.FromArgb(13, 13, 17);
        ForeColor = Color.Gainsboro;
        Font = new Font("Segoe UI", 9.5F);

        BuildInterface();
        RefreshAll();
    }

    private void BuildInterface()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 100,
            BackColor = Color.FromArgb(20, 20, 27),
            Padding = new Padding(24, 8, 24, 8)
        };

        var topLine = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Color.FromArgb(20, 20, 27)
        };

        var title = new Label
        {
            Text = "ROCKONOLA NEON  |  LICENSE MANAGER",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(0, 220, 190)
        };

        var resetDatabase = new Button
        {
            Text = "VACIAR BASE DE DATOS",
            Dock = DockStyle.Right,
            Width = 220,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(105, 25, 32),
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 0, 0, 0),
            Visible = true,
            TabStop = true
        };
        resetDatabase.FlatAppearance.BorderColor = Color.FromArgb(220, 65, 75);
        resetDatabase.FlatAppearance.BorderSize = 1;
        resetDatabase.Click += (_, _) => Execute(ResetDatabase);

        topLine.Controls.Add(title);
        topLine.Controls.Add(resetDatabase);

        var subtitle = new Label
        {
            Text = "Administración local de clientes, equipos, licencias, rentas, pagos y reposiciones",
            Dock = DockStyle.Bottom,
            Height = 24,
            ForeColor = Color.Silver,
            TextAlign = ContentAlignment.MiddleLeft
        };

        header.Controls.Add(subtitle);
        header.Controls.Add(topLine);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(18, 8),
            Font = new Font("Segoe UI", 9.5F)
        };

        AddTab(tabs, "Clientes", "Clientes", "Registro y edición de clientes. Seleccione un cliente y copie su código para usarlo en equipos, licencias y pagos.", AddCustomer, EditCustomer, CopyCustomerCode);
        AddTab(tabs, "Equipos", "Equipos", "Equipos vinculados a cada cliente. Puede desactivar equipos sin borrar su historial.", AddDevice, ToggleDeviceActive);
        AddTab(tabs, "Solicitudes", "Solicitudes", "Importe el JSON, seleccione el cliente y el equipo se registrará automáticamente con código ROCKOLA.", ImportAndRegisterRequest);
        AddTab(tabs, "Licencias", "Licencias", "Emita, renueve o revoque licencias. La clave privada nunca se exporta.", IssueLicense, RenewLicense, RevokeLicense, ExportLicense, ExportPublicKey);
        AddTab(tabs, "Pagos", "Pagos", "Registro de mensualidades y otros pagos recibidos.", AddPayment);
        AddTab(tabs, "Reposiciones", "Reposiciones", "Reemplace un equipo dañado. La licencia anterior quedará marcada como reemplazada.", ReplaceDevice);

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

    private void ResetDatabase()
    {
        var first = MessageBox.Show(this,
            "Esta operación eliminará TODOS los clientes, equipos, solicitudes, licencias, pagos, reposiciones y registros de auditoría de License Manager.\n\n" +
            $"BASE EXACTA QUE SE VACIARÁ:\n{_database.DatabasePath}\n\n" +
            "La base musical de RockolaNeon está fuera de esta ruta y no debe modificarse.\n\n" +
            "Antes se creará una copia de seguridad. Las claves de firma se conservarán.\n\n¿Desea continuar?",
            "Confirmar vaciado de base de datos",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (first != DialogResult.Yes)
            return;

        var second = MessageBox.Show(this,
            "CONFIRMACIÓN FINAL: la base operativa quedará vacía. Esta acción no se puede deshacer desde la aplicación.\n\n¿Vaciar ahora?",
            "Última confirmación",
            MessageBoxButtons.YesNo, MessageBoxIcon.Stop, MessageBoxDefaultButton.Button2);
        if (second != DialogResult.Yes)
            return;

        var backupPath = _database.ResetToEmptyWithBackup();
        RefreshAll();
        MessageBox.Show(this,
            $"La base de datos quedó vacía.\n\nCopia de seguridad creada en:\n{backupPath}\n\nLas claves de firma se conservaron.",
            "Base de datos reiniciada",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AddTab(
        TabControl tabs,
        string name,
        string querySection,
        string description,
        params Action<DataGridView>[] actions)
    {
        var page = new TabPage(name)
        {
            BackColor = Color.FromArgb(16, 16, 21),
            ForeColor = Color.Gainsboro,
            Padding = new Padding(12)
        };

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            WrapContents = false,
            BackColor = Color.FromArgb(16, 16, 21),
            Padding = new Padding(0, 4, 0, 4)
        };

        foreach (var action in actions)
        {
            var button = new Button
            {
                Text = ActionLabel(action.Method.Name),
                AutoSize = true,
                Height = 34,
                Margin = new Padding(0, 0, 8, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(31, 31, 40),
                ForeColor = Color.FromArgb(0, 220, 190),
                Padding = new Padding(10, 0, 10, 0)
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(0, 105, 98);
            button.Click += (_, _) => Execute(() => action(_grids[querySection]));
            toolbar.Controls.Add(button);
        }

        var descriptionLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 32,
            Text = description,
            ForeColor = Color.Silver,
            Padding = new Padding(2, 6, 0, 0)
        };

        var grid = CreateGrid();
        grid.DataError += Grid_DataError;
        _grids[querySection] = grid;

        var refresh = new Button
        {
            Text = "Actualizar",
            Dock = DockStyle.Bottom,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(26, 26, 34),
            ForeColor = Color.Gainsboro
        };
        refresh.Click += (_, _) => Execute(() => RefreshGrid(querySection));

        page.Controls.Add(grid);
        page.Controls.Add(refresh);
        page.Controls.Add(descriptionLabel);
        page.Controls.Add(toolbar);
        tabs.TabPages.Add(page);
    }

    private static string ActionLabel(string methodName) => methodName switch
    {
        nameof(AddCustomer) => "+ Cliente",
        nameof(EditCustomer) => "Editar cliente",
        nameof(CopyCustomerCode) => "Copiar código del cliente",
        nameof(AddDevice) => "+ Equipo",
        nameof(ToggleDeviceActive) => "Activar / desactivar",
        nameof(ImportAndRegisterRequest) => "Importar y registrar equipo",
        nameof(IssueLicense) => "Emitir licencia",
        nameof(RenewLicense) => "Renovar renta",
        nameof(RevokeLicense) => "Revocar licencia",
        nameof(ExportLicense) => "Exportar licencia JSON",
        nameof(ExportPublicKey) => "Exportar clave pública",
        nameof(AddPayment) => "+ Registrar pago",
        nameof(ReplaceDevice) => "Registrar reposición",
        _ => methodName
    };

    private static DataGridView CreateGrid() => new()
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
        AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(24, 24, 31),
            ForeColor = Color.Gainsboro
        },
        RowHeadersVisible = false,
        AllowUserToAddRows = false,
        ReadOnly = true,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    private void AddCustomer(DataGridView _)
    {
        var values = DataEntryDialog.Show(this, "Nuevo cliente",
            new("name", "Nombre del cliente"),
            new("phone", "Teléfono / WhatsApp"),
            new("email", "Correo electrónico"),
            new("notes", "Notas", "", true));
        if (values is null) return;
        _management.AddCustomer(values["name"], values["phone"], values["email"], values["notes"]);
        RefreshGrid("Clientes");
    }

    private void CopyCustomerCode(DataGridView grid)
    {
        var customerId = SelectedId(grid);
        if (customerId is null)
            throw new InvalidOperationException("Seleccione un cliente para copiar su código.");

        Clipboard.SetText(customerId.Value.ToString(CultureInfo.InvariantCulture));
        MessageBox.Show(this, $"Código de cliente copiado: {customerId.Value}",
            "Código copiado", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AddDevice(DataGridView _)
    {
        var values = DataEntryDialog.Show(this, "Registrar equipo",
            CustomerField(),
            new("fingerprint", "Huella de hardware v2 (JSON)"),
            new("name", "Nombre / referencia del equipo"));
        if (values is null) return;
        _management.AddDevice(ParseLong(values["customerId"], "ID del cliente"),
            values["fingerprint"], values["name"]);
        RefreshGrid("Equipos");
    }


    private void EditCustomer(DataGridView grid)
    {
        if (grid.SelectedRows.Count == 0)
            throw new InvalidOperationException("Seleccione un cliente para editar.");
        var row = grid.SelectedRows[0];
        var values = DataEntryDialog.Show(this, "Editar cliente",
            new("name", "Nombre del cliente", Convert.ToString(row.Cells["Cliente"].Value) ?? ""),
            new("phone", "Teléfono / WhatsApp", Convert.ToString(row.Cells["Telefono"].Value) ?? ""),
            new("email", "Correo electrónico", Convert.ToString(row.Cells["Correo"].Value) ?? ""),
            new("notes", "Notas", Convert.ToString(row.Cells["Notas"].Value) ?? ""));
        if (values is null) return;
        _management.UpdateCustomer(SelectedId(grid)!.Value,
            values["name"], values["phone"], values["email"], values["notes"]);
        RefreshGrid("Clientes");
    }

    private void ToggleDeviceActive(DataGridView grid)
    {
        if (grid.SelectedRows.Count == 0)
            throw new InvalidOperationException("Seleccione un equipo.");
        var row = grid.SelectedRows[0];
        var isActive = Convert.ToInt64(row.Cells["Activo"].Value, CultureInfo.InvariantCulture) == 1;
        _management.SetDeviceActive(SelectedId(grid)!.Value, !isActive);
        RefreshGrid("Equipos");
    }

    private void ImportAndRegisterRequest(DataGridView _)
    {
        var values = DataEntryDialog.Show(this, "Importar y registrar equipo",
            new DataEntryField("json", "Contenido JSON de la solicitud RockolaNeon", "", true),
            CustomerField(),
            new("name", "Nombre / referencia del equipo"));
        if (values is null) return;

        string computerName;
        try
        {
            using var request = System.Text.Json.JsonDocument.Parse(values["json"]);
            computerName = request.RootElement.TryGetProperty("computerName", out var name)
                ? name.GetString() ?? "" : "";
        }
        catch (System.Text.Json.JsonException)
        {
            throw new InvalidDataException("El contenido no es un JSON de solicitud válido.");
        }

        var displayName = string.IsNullOrWhiteSpace(values["name"])
            ? computerName : values["name"];

        var deviceId = _management.ImportAndRegisterActivationRequest(
            values["json"],
            ParseLong(values["customerId"], "ID de cliente"),
            displayName);

        RefreshGrid("Solicitudes");
        RefreshGrid("Equipos");
        MessageBox.Show(this,
            $"Solicitud importada y equipo registrado correctamente.\nID interno: {deviceId}\nCódigo Rockonola- asignado automáticamente.",
            "Equipo registrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void IssueLicense(DataGridView _)
    {
        var values = DataEntryDialog.Show(this, "Emitir licencia",
            CustomerField(),
            new("deviceId", "ID del equipo"),
            new("type", "Modalidad: RENTAL o PERMANENT", "RENTAL"),
            new("start", "Fecha de inicio (AAAA-MM-DD)", DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd")),
            new("months", "Meses (solo RENTAL)", "1"));
        if (values is null) return;

        var type = values["type"].Trim().Equals("PERMANENT", StringComparison.OrdinalIgnoreCase)
            ? LicenseType.Permanent : LicenseType.Rental;
        var start = ParseDate(values["start"], "Fecha de inicio");
        var months = type == LicenseType.Rental ? ParseInt(values["months"], "Meses") : 1;
        _management.IssueLicense(ParseLong(values["customerId"], "ID del cliente"),
            ParseLong(values["deviceId"], "ID del equipo"), type, start, months);
        RefreshGrid("Licencias");
    }

    private void RenewLicense(DataGridView grid)
    {
        var selectedId = SelectedId(grid);
        if (selectedId is null)
            throw new InvalidOperationException("Seleccione una licencia en la tabla.");

        var values = DataEntryDialog.Show(this, "Renovar licencia",
            new("months", "Meses adicionales", "1"),
            new("restart", "Nueva fecha de inicio si ya venció (AAAA-MM-DD; dejar vacío si es anticipada)"));
        if (values is null) return;

        DateOnly? restart = string.IsNullOrWhiteSpace(values["restart"])
            ? null : ParseDate(values["restart"], "Nueva fecha de inicio");
        _management.RenewLicense(selectedId.Value, ParseInt(values["months"], "Meses"), restart);
        RefreshGrid("Licencias");
    }


    private void RevokeLicense(DataGridView grid)
    {
        var selectedId = SelectedId(grid);
        if (selectedId is null)
            throw new InvalidOperationException("Seleccione una licencia.");
        var values = DataEntryDialog.Show(this, "Revocar licencia",
            new DataEntryField("reason", "Motivo de revocación", "", true));
        if (values is null) return;
        _management.RevokeLicense(selectedId.Value, values["reason"]);
        RefreshGrid("Licencias");
    }


    private void ExportLicense(DataGridView grid)
    {
        var selectedId = SelectedId(grid);
        if (selectedId is null)
            throw new InvalidOperationException("Seleccione una licencia activa para exportar.");

        using var dialog = new SaveFileDialog
        {
            Title = "Guardar archivo de activación",
            Filter = "Licencia RockolaNeon (*.json)|*.json",
            FileName = $"rockolaneon-license-{selectedId.Value}.json"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dialog.FileName, _management.GetLicenseExportJson(selectedId.Value));
        MessageBox.Show(this,
            "Archivo de licencia generado. Envíelo al cliente por WhatsApp o por el medio acordado.",
            "Licencia exportada", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ExportPublicKey(DataGridView _)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar clave pública de verificación",
            Filter = "PEM (*.pem)|*.pem|Todos los archivos (*.*)|*.*",
            FileName = "rockolaneon-license-public-key.pem"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dialog.FileName, _management.ExportPublicKeyPem());
        MessageBox.Show(this, "Clave pública exportada. Esta clave sí puede integrarse en el cliente.",
            "Exportación completada", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AddPayment(DataGridView _)
    {
        var values = DataEntryDialog.Show(this, "Registrar pago",
            new("customerId", "ID del cliente"),
            new("licenseId", "ID de licencia (opcional)"),
            new("amount", "Monto"),
            new("currency", "Moneda (NIO, USD, etc.)", "NIO"),
            new("date", "Fecha de pago (AAAA-MM-DD)", DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd")),
            new("method", "Método de pago"),
            new("reference", "Referencia"),
            new("notes", "Notas"));
        if (values is null) return;
        long? licenseId = string.IsNullOrWhiteSpace(values["licenseId"])
            ? null : ParseLong(values["licenseId"], "ID de licencia");
        _management.AddPayment(ParseLong(values["customerId"], "ID del cliente"),
            licenseId, ParseDecimal(values["amount"], "Monto"), values["currency"],
            ParseDate(values["date"], "Fecha de pago"), values["method"], values["reference"], values["notes"]);
        RefreshGrid("Pagos");
    }

    private void ReplaceDevice(DataGridView grid)
    {
        var values = DataEntryDialog.Show(this, "Reposición de equipo",
            new("licenseId", "ID de la licencia anterior (ver pestaña Licencias)"),
            new("fingerprint", "Huella v2 (JSON) del nuevo equipo"),
            new("name", "Nombre / referencia del nuevo equipo"),
            new("reason", "Motivo de la reposición", "Daño o falla del equipo", true),
            new("warranty", "¿Reposición de garantía? (SI / NO)", "NO"));
        if (values is null) return;
        var warranty = values["warranty"].Equals("SI", StringComparison.OrdinalIgnoreCase)
            || values["warranty"].Equals("S", StringComparison.OrdinalIgnoreCase);
        _management.ReplaceDevice(ParseLong(values["licenseId"], "ID de licencia"), values["fingerprint"],
            values["name"], values["reason"], warranty);
        RefreshGrid("Reposiciones");
        RefreshGrid("Equipos");
        RefreshGrid("Licencias");
    }

    private void Grid_DataError(object? sender, DataGridViewDataErrorEventArgs e)
    {
        if (sender is not DataGridView grid)
            return;

        e.ThrowException = false;
        if (_gridDataErrorShown)
            return;

        _gridDataErrorShown = true;
        var columnName = e.ColumnIndex >= 0 && e.ColumnIndex < grid.Columns.Count
            ? grid.Columns[e.ColumnIndex].Name : "(sin columna)";
        var cellType = e.ColumnIndex >= 0 && e.ColumnIndex < grid.Columns.Count
            ? grid.Columns[e.ColumnIndex].CellType.Name : "(desconocido)";
        var value = e.RowIndex >= 0 && e.RowIndex < grid.Rows.Count
            && e.ColumnIndex >= 0 && e.ColumnIndex < grid.Columns.Count
            ? grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value : null;
        var valueType = value?.GetType().FullName ?? "null";
        var preview = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "null";
        if (preview.Length > 100) preview = preview[..100];

        MessageBox.Show(this,
            $"Diagnóstico de cuadrícula\nPestaña: {grid.Parent?.Text ?? "(no disponible)"}\n" +
            $"Fila: {e.RowIndex}\nColumna: {columnName}\nTipo de celda: {cellType}\n" +
            $"Tipo del valor: {valueType}\nValor: {preview}\nError: {e.Exception?.Message}",
            "Error de formato de datos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void RefreshAll()
    {
        foreach (var section in _grids.Keys.ToArray())
            RefreshGrid(section);
    }

    private void RefreshGrid(string section)
    {
        if (_grids.TryGetValue(section, out var grid))
            grid.DataSource = _queries.GetTable(section);
    }

    private DataEntryField CustomerField()
    {
        var customers = _queries.GetTable("Clientes");
        var options = customers.Rows
            .Cast<System.Data.DataRow>()
            .Select(row => new DataEntryOption(
                Convert.ToString(row["Id"], CultureInfo.InvariantCulture) ?? "",
                Convert.ToString(row["Cliente"], CultureInfo.CurrentCulture) ?? ""))
            .Where(option => !string.IsNullOrWhiteSpace(option.Value))
            .OrderBy(option => option.Text, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        if (options.Count == 0)
            throw new InvalidOperationException("Primero registre al menos un cliente en la pestaña Clientes.");

        return new DataEntryField("customerId", "Seleccione el cliente", options[0].Value, Options: options);
    }

    private static long? SelectedId(DataGridView grid)
    {
        if (grid.SelectedRows.Count == 0 || !grid.Columns.Contains("Id"))
            return null;
        return Convert.ToInt64(grid.SelectedRows[0].Cells["Id"].Value, CultureInfo.InvariantCulture);
    }

    private static long ParseLong(string value, string label)
        => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : throw new FormatException($"{label}: introduzca un número entero válido.");

    private static int ParseInt(string value, string label)
        => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : throw new FormatException($"{label}: introduzca un número entero válido.");

    private static decimal ParseDecimal(string value, string label)
        => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : throw new FormatException($"{label}: use formato 1000.00.");

    private static DateOnly ParseDate(string value, string label)
        => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var parsed)
            ? parsed : throw new FormatException($"{label}: use el formato AAAA-MM-DD.");

    private void Execute(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "No se pudo completar la operación",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
