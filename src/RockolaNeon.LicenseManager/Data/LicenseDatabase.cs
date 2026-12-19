using Microsoft.Data.Sqlite;

namespace RockolaNeon.LicenseManager.Data;

public sealed class LicenseDatabase
{
    private const string DatabaseFileName = "rockolaneon_licenses.db";
    private readonly string _databasePath;
    private readonly string _connectionString;

    public LicenseDatabase()
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RockolaNeonLicenseManager",
            "Data");

        root = Path.GetFullPath(root);
        Directory.CreateDirectory(root);
        _databasePath = Path.GetFullPath(Path.Combine(root, DatabaseFileName));
        ValidateDatabaseTarget();
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
    }

    public string DatabasePath => _databasePath;

    // Destructive operations are restricted to the dedicated License Manager database.
    // This guard prevents a changed path/configuration from ever targeting RockolaNeon's music DB.
    private void ValidateDatabaseTarget()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var expectedRoot = Path.GetFullPath(Path.Combine(
            localAppData, "RockolaNeonLicenseManager", "Data"));
        var expectedPath = Path.GetFullPath(Path.Combine(expectedRoot, DatabaseFileName));
        var actualPath = Path.GetFullPath(_databasePath);
        var rockolaMusicDb = Path.GetFullPath(Path.Combine(
            localAppData, "RockolaNeon", "rockolaneon.db"));

        if (!string.Equals(actualPath, expectedPath, StringComparison.OrdinalIgnoreCase)
            || string.Equals(actualPath, rockolaMusicDb, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(actualPath), DatabaseFileName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Operación cancelada por seguridad: la ruta no corresponde a la base exclusiva de License Manager. " +
                $"Ruta detectada: {actualPath}");
        }
    }

    public string ResetToEmptyWithBackup()
    {
        ValidateDatabaseTarget();
        var backupDirectory = Path.Combine(Path.GetDirectoryName(_databasePath)!, "Backups");
        Directory.CreateDirectory(backupDirectory);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var backupPath = Path.Combine(backupDirectory, $"rockolaneon_licenses-before-reset-{timestamp}.db");

        using (var source = new SqliteConnection(_connectionString))
        using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = backupPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString()))
        {
            source.Open();
            destination.Open();
            source.BackupDatabase(destination);
        }

        ValidateDatabaseTarget();
        using (var connection = new SqliteConnection(_connectionString))
        {
            connection.Open();
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                DELETE FROM Replacements;
                DELETE FROM Payments;
                DELETE FROM Licenses;
                DELETE FROM ActivationRequests;
                DELETE FROM Devices;
                DELETE FROM Customers;
                DELETE FROM AuditLog;
                DELETE FROM sqlite_sequence
                WHERE name IN ('Replacements', 'Payments', 'Licenses', 'ActivationRequests',
                               'Devices', 'Customers', 'AuditLog');
                """;
            command.ExecuteNonQuery();
            transaction.Commit();
        }

        return backupPath;
    }

    public void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA foreign_keys = ON;

            CREATE TABLE IF NOT EXISTS Customers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomerCode TEXT NOT NULL UNIQUE,
                Name TEXT NOT NULL,
                Phone TEXT NULL,
                Email TEXT NULL,
                Notes TEXT NULL,
                CreatedUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Devices (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomerId INTEGER NOT NULL,
                DeviceCode TEXT NOT NULL UNIQUE,
                HardwareFingerprint TEXT NOT NULL,
                DisplayName TEXT NULL,
                FirstSeenUtc TEXT NOT NULL,
                IsActive INTEGER NOT NULL DEFAULT 1,
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id)
            );

            CREATE INDEX IF NOT EXISTS IX_Devices_CustomerId ON Devices(CustomerId);
            CREATE INDEX IF NOT EXISTS IX_Devices_Fingerprint ON Devices(HardwareFingerprint);

            CREATE TABLE IF NOT EXISTS ActivationRequests (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                RequestUid TEXT NOT NULL UNIQUE,
                CustomerId INTEGER NULL,
                DeviceCode TEXT NOT NULL,
                HardwareFingerprint TEXT NOT NULL,
                RequestJson TEXT NOT NULL,
                ReceivedUtc TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Pending',
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id)
            );

            CREATE TABLE IF NOT EXISTS Licenses (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LicenseUid TEXT NOT NULL UNIQUE,
                CustomerId INTEGER NOT NULL,
                DeviceId INTEGER NOT NULL,
                Type INTEGER NOT NULL,
                StartDate TEXT NOT NULL,
                EndDate TEXT NULL,
                Status INTEGER NOT NULL,
                SignedPayload TEXT NOT NULL,
                Signature TEXT NOT NULL,
                CreatedUtc TEXT NOT NULL,
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id),
                FOREIGN KEY (DeviceId) REFERENCES Devices(Id)
            );

            CREATE INDEX IF NOT EXISTS IX_Licenses_CustomerId ON Licenses(CustomerId);
            CREATE INDEX IF NOT EXISTS IX_Licenses_DeviceId ON Licenses(DeviceId);
            CREATE INDEX IF NOT EXISTS IX_Licenses_Status ON Licenses(Status);

            CREATE TABLE IF NOT EXISTS Payments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomerId INTEGER NOT NULL,
                LicenseId INTEGER NULL,
                AmountMinor INTEGER NOT NULL,
                Currency TEXT NOT NULL DEFAULT 'NIO',
                PaidOn TEXT NOT NULL,
                Method TEXT NULL,
                Reference TEXT NULL,
                Notes TEXT NULL,
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id),
                FOREIGN KEY (LicenseId) REFERENCES Licenses(Id)
            );

            CREATE TABLE IF NOT EXISTS Replacements (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PreviousDeviceId INTEGER NOT NULL,
                ReplacementDeviceId INTEGER NOT NULL,
                PreviousLicenseId INTEGER NULL,
                ReplacementLicenseId INTEGER NULL,
                Reason TEXT NOT NULL,
                IsWarrantyReplacement INTEGER NOT NULL DEFAULT 0,
                CreatedUtc TEXT NOT NULL,
                FOREIGN KEY (PreviousDeviceId) REFERENCES Devices(Id),
                FOREIGN KEY (ReplacementDeviceId) REFERENCES Devices(Id),
                FOREIGN KEY (PreviousLicenseId) REFERENCES Licenses(Id),
                FOREIGN KEY (ReplacementLicenseId) REFERENCES Licenses(Id)
            );

            CREATE TABLE IF NOT EXISTS AuditLog (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EntityType TEXT NOT NULL,
                EntityId INTEGER NULL,
                Action TEXT NOT NULL,
                Details TEXT NULL,
                CreatedUtc TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }
}
