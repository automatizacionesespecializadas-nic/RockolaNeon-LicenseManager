using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using RockolaNeon.LicenseManager.Models;
using RockolaNeon.LicenseManager.Security;

namespace RockolaNeon.LicenseManager.Services;

public sealed class LicenseManagementService
{
    private readonly string _connectionString;
    private readonly LicenseSigningService _signer;

    public LicenseManagementService(string databasePath, LicenseSigningService signer)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
        _signer = signer;
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON;";
        command.ExecuteNonQuery();
        return connection;
    }

    public long AddCustomer(string name, string? phone, string? email, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("El nombre del cliente es obligatorio.", nameof(name));

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Customers (CustomerCode, Name, Phone, Email, Notes, CreatedUtc)
            VALUES ($code, $name, $phone, $email, $notes, $created);
            """;
        command.Parameters.AddWithValue("$code", $"CLI-{Guid.NewGuid():N}"[..12].ToUpperInvariant());
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$phone", DbValue(phone));
        command.Parameters.AddWithValue("$email", DbValue(email));
        command.Parameters.AddWithValue("$notes", DbValue(notes));
        command.Parameters.AddWithValue("$created", UtcNow());
        return ExecuteInsertAndGetId(connection, null, command);
    }


    public void UpdateCustomer(long customerId, string name, string? phone, string? email, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("El nombre del cliente es obligatorio.", nameof(name));

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Customers
            SET Name = $name, Phone = $phone, Email = $email, Notes = $notes
            WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$phone", DbValue(phone));
        command.Parameters.AddWithValue("$email", DbValue(email));
        command.Parameters.AddWithValue("$notes", DbValue(notes));
        command.Parameters.AddWithValue("$id", customerId);
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("No se encontró el cliente.");
    }

    public void SetDeviceActive(long deviceId, bool active)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Devices SET IsActive = $active WHERE Id = $id;";
        command.Parameters.AddWithValue("$active", active ? 1 : 0);
        command.Parameters.AddWithValue("$id", deviceId);
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("No se encontró el equipo.");
    }

    public void RevokeLicense(long licenseId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Debe indicar el motivo de la revocación.", nameof(reason));

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE Licenses SET Status = $status
                WHERE Id = $id AND Status = $active;
                """;
            update.Parameters.AddWithValue("$status", (int)LicenseStatus.Revoked);
            update.Parameters.AddWithValue("$id", licenseId);
            update.Parameters.AddWithValue("$active", (int)LicenseStatus.Active);
            if (update.ExecuteNonQuery() == 0)
                throw new InvalidOperationException("No se encontró una licencia activa para revocar.");
        }

        using (var audit = connection.CreateCommand())
        {
            audit.Transaction = transaction;
            audit.CommandText = """
                INSERT INTO AuditLog (EntityType, EntityId, Action, Details, CreatedUtc)
                VALUES ('License', $id, 'Revoked', $reason, $created);
                """;
            audit.Parameters.AddWithValue("$id", licenseId);
            audit.Parameters.AddWithValue("$reason", reason.Trim());
            audit.Parameters.AddWithValue("$created", UtcNow());
            audit.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public long AddDevice(long customerId, string hardwareFingerprint, string? displayName)
    {
        ValidateFingerprint(hardwareFingerprint);

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        using (var check = connection.CreateCommand())
        {
            check.Transaction = transaction;
            check.CommandText = "SELECT COUNT(*) FROM Customers WHERE Id = $id;";
            check.Parameters.AddWithValue("$id", customerId);
            if (Convert.ToInt64(check.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
                throw new InvalidOperationException("El cliente seleccionado no existe.");
        }

        long nextId;
        using (var duplicate = connection.CreateCommand())
        {
            duplicate.Transaction = transaction;
            duplicate.CommandText = "SELECT DeviceCode, HardwareFingerprint FROM Devices;";
            string? existingCode = null;
            using (var reader = duplicate.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (FingerprintsMatch(reader.GetString(1), hardwareFingerprint))
                    {
                        existingCode = reader.GetString(0);
                        break;
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(existingCode))
                throw new InvalidOperationException($"Esta huella ya está registrada en el equipo {existingCode}.");
        }

        using (var next = connection.CreateCommand())
        {
            next.Transaction = transaction;
            next.CommandText = "SELECT COALESCE(MAX(Id), 0) + 1 FROM Devices;";
            nextId = Convert.ToInt64(next.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Devices
                (CustomerId, DeviceCode, HardwareFingerprint, DisplayName, FirstSeenUtc, IsActive)
            VALUES
                ($customer, $code, $fingerprint, $name, $created, 1);
            """;
        command.Parameters.AddWithValue("$customer", customerId);
        command.Parameters.AddWithValue("$code", $"Rockonola-{nextId:000000}");
        command.Parameters.AddWithValue("$fingerprint", NormalizeFingerprintForStorage(hardwareFingerprint));
        command.Parameters.AddWithValue("$name", DbValue(displayName));
        command.Parameters.AddWithValue("$created", UtcNow());
        var id = ExecuteInsertAndGetId(connection, transaction, command);
        transaction.Commit();
        return id;
    }

    public long ImportActivationRequest(string requestJson)
    {
        using var document = JsonDocument.Parse(requestJson);
        var root = document.RootElement;
        var requestUid = RequiredString(root, "requestUid");
        var fingerprint = ReadFingerprint(root);
        _ = RequiredString(root, "computerName");
        var received = UtcNow();

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO ActivationRequests
                (RequestUid, CustomerId, DeviceCode, HardwareFingerprint, RequestJson, ReceivedUtc, Status)
            VALUES ($uid, NULL, 'PENDING', $fingerprint, $json, $received, 'Pending');
            """;
        command.Parameters.AddWithValue("$uid", requestUid);
        command.Parameters.AddWithValue("$fingerprint", fingerprint);
        command.Parameters.AddWithValue("$json", requestJson);
        command.Parameters.AddWithValue("$received", received);
        return ExecuteInsertAndGetId(connection, null, command);
    }

    public long ImportAndRegisterActivationRequest(
        string requestJson, long customerId, string? displayName)
    {
        using var document = JsonDocument.Parse(requestJson);
        var root = document.RootElement;
        var requestUid = RequiredString(root, "requestUid");
        var fingerprint = ReadFingerprint(root);
        var computerName = RequiredString(root, "computerName");
        var effectiveName = string.IsNullOrWhiteSpace(displayName) ? computerName : displayName.Trim();

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        using (var duplicateRequest = connection.CreateCommand())
        {
            duplicateRequest.Transaction = transaction;
            duplicateRequest.CommandText = "SELECT COUNT(*) FROM ActivationRequests WHERE RequestUid = $uid;";
            duplicateRequest.Parameters.AddWithValue("$uid", requestUid);
            if (Convert.ToInt64(duplicateRequest.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                throw new InvalidOperationException("Esta solicitud ya fue importada. No la vuelva a importar.");
        }

        var existingCode = FindMatchingDeviceCode(connection, transaction, fingerprint);
        if (!string.IsNullOrWhiteSpace(existingCode))
            throw new InvalidOperationException(
                $"Esta huella ya coincide con el equipo {existingCode}. No se creará otro equipo.");

        using (var customer = connection.CreateCommand())
        {
            customer.Transaction = transaction;
            customer.CommandText = "SELECT COUNT(*) FROM Customers WHERE Id = $id;";
            customer.Parameters.AddWithValue("$id", customerId);
            if (Convert.ToInt64(customer.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
                throw new InvalidOperationException("El cliente seleccionado no existe.");
        }

        var next = NextDeviceNumber(connection, transaction);
        using (var request = connection.CreateCommand())
        {
            request.Transaction = transaction;
            request.CommandText = """
                INSERT INTO ActivationRequests
                    (RequestUid, CustomerId, DeviceCode, HardwareFingerprint, RequestJson, ReceivedUtc, Status)
                VALUES ($uid, $customer, $device, $fingerprint, $json, $received, 'Registered');
                """;
            request.Parameters.AddWithValue("$uid", requestUid);
            request.Parameters.AddWithValue("$customer", customerId);
            request.Parameters.AddWithValue("$device", $"Rockonola-{next:000000}");
            request.Parameters.AddWithValue("$fingerprint", fingerprint);
            request.Parameters.AddWithValue("$json", requestJson);
            request.Parameters.AddWithValue("$received", UtcNow());
            request.ExecuteNonQuery();
        }

        using var insertDevice = connection.CreateCommand();
        insertDevice.Transaction = transaction;
        insertDevice.CommandText = """
            INSERT INTO Devices
                (CustomerId, DeviceCode, HardwareFingerprint, DisplayName, FirstSeenUtc, IsActive)
            VALUES
                ($customer, $code, $fingerprint, $name, $created, 1);
            """;
        insertDevice.Parameters.AddWithValue("$customer", customerId);
        insertDevice.Parameters.AddWithValue("$code", $"Rockonola-{next:000000}");
        insertDevice.Parameters.AddWithValue("$fingerprint", fingerprint);
        insertDevice.Parameters.AddWithValue("$name", DbValue(effectiveName));
        insertDevice.Parameters.AddWithValue("$created", UtcNow());
        var deviceId = ExecuteInsertAndGetId(connection, transaction, insertDevice);

        transaction.Commit();
        return deviceId;
    }


    public long RegisterActivationRequest(long requestId, long customerId, string? displayName)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        string fingerprint;
        using (var request = connection.CreateCommand())
        {
            request.Transaction = transaction;
            request.CommandText = """
                SELECT HardwareFingerprint, Status
                FROM ActivationRequests WHERE Id = $id;
                """;
            request.Parameters.AddWithValue("$id", requestId);
            using var reader = request.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("No se encontró la solicitud de activación.");
            fingerprint = reader.GetString(0);
            if (!reader.GetString(1).Equals("Pending", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La solicitud ya fue procesada.");
        }

        ValidateFingerprint(fingerprint);
        using (var customer = connection.CreateCommand())
        {
            customer.Transaction = transaction;
            customer.CommandText = "SELECT COUNT(*) FROM Customers WHERE Id = $id;";
            customer.Parameters.AddWithValue("$id", customerId);
            if (Convert.ToInt64(customer.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
                throw new InvalidOperationException("El cliente seleccionado no existe.");
        }

        using (var duplicate = connection.CreateCommand())
        {
            duplicate.Transaction = transaction;
            duplicate.CommandText = """
                SELECT DeviceCode FROM Devices
                WHERE UPPER(HardwareFingerprint) = $fingerprint
                LIMIT 1;
                """;
            duplicate.Parameters.AddWithValue("$fingerprint", fingerprint.Trim().ToUpperInvariant());
            var existingCode = duplicate.ExecuteScalar() as string;
            if (!string.IsNullOrWhiteSpace(existingCode))
                throw new InvalidOperationException(
                    $"Esta huella ya pertenece al equipo {existingCode}. No se creará otro equipo.");
        }

        var next = NextDeviceNumber(connection, transaction);
        long deviceId;
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO Devices
                    (CustomerId, DeviceCode, HardwareFingerprint, DisplayName, FirstSeenUtc, IsActive)
                VALUES
                    ($customer, $code, $fingerprint, $name, $created, 1);
                """;
            insert.Parameters.AddWithValue("$customer", customerId);
            insert.Parameters.AddWithValue("$code", $"Rockonola-{next:000000}");
            insert.Parameters.AddWithValue("$fingerprint", NormalizeFingerprintForStorage(fingerprint));
            insert.Parameters.AddWithValue("$name", DbValue(displayName));
            insert.Parameters.AddWithValue("$created", UtcNow());
            deviceId = ExecuteInsertAndGetId(connection, transaction, insert);
        }

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE ActivationRequests
                SET CustomerId = $customer, DeviceCode = $device, Status = 'Registered'
                WHERE Id = $id;
                """;
            update.Parameters.AddWithValue("$customer", customerId);
            update.Parameters.AddWithValue("$device", $"Rockonola-{next:000000}");
            update.Parameters.AddWithValue("$id", requestId);
            update.ExecuteNonQuery();
        }

        transaction.Commit();
        return deviceId;
    }

    public long IssueLicense(
        long customerId,
        long deviceId,
        LicenseType type,
        DateOnly startDate,
        int rentalMonths = 1)
    {
        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type));

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        var device = ReadDevice(connection, transaction, deviceId);
        if (device.CustomerId != customerId || !device.IsActive)
            throw new InvalidOperationException("El equipo no pertenece al cliente o está inactivo.");

        DateOnly? endDate = type == LicenseType.Rental
            ? LicenseRules.CalculateRentalEndDate(startDate, rentalMonths)
            : null;

        var licenseId = InsertSignedLicense(connection, transaction, customerId, device,
            type, startDate, endDate);
        transaction.Commit();
        return licenseId;
    }

    public long RenewLicense(long licenseId, int additionalMonths, DateOnly? restartDate = null)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        var current = ReadLicense(connection, transaction, licenseId);

        if (current.Type != LicenseType.Rental || current.EndDate is null)
            throw new InvalidOperationException("Solo las licencias de renta pueden renovarse.");

        if (current.Status is LicenseStatus.Revoked or LicenseStatus.Replaced)
            throw new InvalidOperationException("No se puede renovar una licencia revocada o reemplazada.");

        var today = DateOnly.FromDateTime(DateTime.Today);
        DateOnly newStart;
        DateOnly newEnd;

        if (today <= current.EndDate.Value)
        {
            newStart = current.StartDate;
            newEnd = LicenseRules.CalculateRenewalEndDate(current.EndDate.Value, additionalMonths);
        }
        else
        {
            if (restartDate is null)
                throw new InvalidOperationException("La licencia ya venció. Debe indicar la nueva fecha de inicio.");
            newStart = restartDate.Value;
            newEnd = LicenseRules.CalculateNewRentalEndDate(newStart, additionalMonths);
        }

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = "UPDATE Licenses SET Status = $status WHERE Id = $id;";
            update.Parameters.AddWithValue("$status", (int)LicenseStatus.Replaced);
            update.Parameters.AddWithValue("$id", licenseId);
            update.ExecuteNonQuery();
        }

        var device = ReadDevice(connection, transaction, current.DeviceId);
        var newId = InsertSignedLicense(connection, transaction, current.CustomerId, device,
            LicenseType.Rental, newStart, newEnd);
        transaction.Commit();
        return newId;
    }

    public long AddPayment(long customerId, long? licenseId, decimal amount, string currency,
        DateOnly paidOn, string? method, string? reference, string? notes)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "El monto debe ser mayor que cero.");

        var minorUnits = decimal.ToInt64(decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Payments
                (CustomerId, LicenseId, AmountMinor, Currency, PaidOn, Method, Reference, Notes)
            VALUES
                ($customer, $license, $amount, $currency, $paid, $method, $reference, $notes);
            """;
        command.Parameters.AddWithValue("$customer", customerId);
        command.Parameters.AddWithValue("$license", licenseId is null ? DBNull.Value : licenseId.Value);
        command.Parameters.AddWithValue("$amount", minorUnits);
        command.Parameters.AddWithValue("$currency", string.IsNullOrWhiteSpace(currency) ? "NIO" : currency.Trim().ToUpperInvariant());
        command.Parameters.AddWithValue("$paid", paidOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$method", DbValue(method));
        command.Parameters.AddWithValue("$reference", DbValue(reference));
        command.Parameters.AddWithValue("$notes", DbValue(notes));
        return ExecuteInsertAndGetId(connection, null, command);
    }

    public long ReplaceDevice(long previousLicenseId, string newFingerprint,
        string? newDeviceName, string reason, bool warrantyReplacement)
    {
        ValidateFingerprint(newFingerprint);
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Debe indicar el motivo de la reposición.", nameof(reason));

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        var previousLicense = ReadLicense(connection, transaction, previousLicenseId);
        if (previousLicense.Status is LicenseStatus.Revoked or LicenseStatus.Replaced)
            throw new InvalidOperationException("La licencia anterior ya no está activa.");

        var previousDevice = ReadDevice(connection, transaction, previousLicense.DeviceId);
        long replacementDeviceId;
        long replacementLicenseId;

        using (var insertDevice = connection.CreateCommand())
        {
            insertDevice.Transaction = transaction;
            insertDevice.CommandText = """
                INSERT INTO Devices
                    (CustomerId, DeviceCode, HardwareFingerprint, DisplayName, FirstSeenUtc, IsActive)
                VALUES
                    ($customer, $code, $fingerprint, $name, $created, 1);
                """;
            var next = NextDeviceNumber(connection, transaction);
            insertDevice.Parameters.AddWithValue("$customer", previousLicense.CustomerId);
            insertDevice.Parameters.AddWithValue("$code", $"Rockonola-{next:000000}");
            insertDevice.Parameters.AddWithValue("$fingerprint", NormalizeFingerprintForStorage(newFingerprint));
            insertDevice.Parameters.AddWithValue("$name", DbValue(newDeviceName));
            insertDevice.Parameters.AddWithValue("$created", UtcNow());
            replacementDeviceId = ExecuteInsertAndGetId(connection, transaction, insertDevice);
        }

        var replacementDevice = ReadDevice(connection, transaction, replacementDeviceId);
        replacementLicenseId = InsertSignedLicense(
            connection, transaction, previousLicense.CustomerId, replacementDevice,
            previousLicense.Type, previousLicense.StartDate, previousLicense.EndDate);

        using (var updateDevice = connection.CreateCommand())
        {
            updateDevice.Transaction = transaction;
            updateDevice.CommandText = "UPDATE Devices SET IsActive = 0 WHERE Id = $id;";
            updateDevice.Parameters.AddWithValue("$id", previousDevice.Id);
            updateDevice.ExecuteNonQuery();
        }

        using (var updateLicense = connection.CreateCommand())
        {
            updateLicense.Transaction = transaction;
            updateLicense.CommandText = "UPDATE Licenses SET Status = $status WHERE Id = $id;";
            updateLicense.Parameters.AddWithValue("$status", (int)LicenseStatus.Replaced);
            updateLicense.Parameters.AddWithValue("$id", previousLicenseId);
            updateLicense.ExecuteNonQuery();
        }

        using (var insertReplacement = connection.CreateCommand())
        {
            insertReplacement.Transaction = transaction;
            insertReplacement.CommandText = """
                INSERT INTO Replacements
                    (PreviousDeviceId, ReplacementDeviceId, PreviousLicenseId,
                     ReplacementLicenseId, Reason, IsWarrantyReplacement, CreatedUtc)
                VALUES
                    ($oldDevice, $newDevice, $oldLicense, $newLicense, $reason, $warranty, $created);
                """;
            insertReplacement.Parameters.AddWithValue("$oldDevice", previousDevice.Id);
            insertReplacement.Parameters.AddWithValue("$newDevice", replacementDeviceId);
            insertReplacement.Parameters.AddWithValue("$oldLicense", previousLicenseId);
            insertReplacement.Parameters.AddWithValue("$newLicense", replacementLicenseId);
            insertReplacement.Parameters.AddWithValue("$reason", reason.Trim());
            insertReplacement.Parameters.AddWithValue("$warranty", warrantyReplacement ? 1 : 0);
            insertReplacement.Parameters.AddWithValue("$created", UtcNow());
            insertReplacement.ExecuteNonQuery();
        }

        transaction.Commit();
        return replacementLicenseId;
    }


    public string GetLicenseExportJson(long licenseId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT SignedPayload, Signature, Status
            FROM Licenses WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$id", licenseId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("No se encontró la licencia.");
        if ((LicenseStatus)reader.GetInt32(2) != LicenseStatus.Active)
            throw new InvalidOperationException("Solo se pueden exportar licencias activas.");

        var payloadJson = reader.GetString(0);
        var signature = reader.GetString(1);
        using var payloadDocument = JsonDocument.Parse(payloadJson);
        return JsonSerializer.Serialize(new
        {
            payloadJson,
            signature
        }, new JsonSerializerOptions { WriteIndented = true });
    }

    public string ExportPublicKeyPem() => _signer.ExportPublicKeyPem();

    public static bool VerifyLicense(string payload, string signature, string publicKeyPem)
        => LicenseSigningService.Verify(payload, signature, publicKeyPem);

    private long InsertSignedLicense(SqliteConnection connection, SqliteTransaction transaction,
        long customerId, Device device, LicenseType type, DateOnly startDate, DateOnly? endDate)
    {
        var customerCode = ScalarString(connection, transaction,
            "SELECT CustomerCode FROM Customers WHERE Id = $id;", "$id", customerId);

        var uid = Guid.NewGuid().ToString("N");
        var payload = new LicensePayload(
            2, uid, customerCode, device.DeviceCode, device.DisplayName ?? device.DeviceCode,
            device.HardwareFingerprint, type == LicenseType.Rental ? "RENTAL" : "PERMANENT",
            startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            endDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));

        var signed = _signer.Sign(payload);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Licenses
                (LicenseUid, CustomerId, DeviceId, Type, StartDate, EndDate, Status,
                 SignedPayload, Signature, CreatedUtc)
            VALUES
                ($uid, $customer, $device, $type, $start, $end, $status,
                 $payload, $signature, $created);
            """;
        command.Parameters.AddWithValue("$uid", uid);
        command.Parameters.AddWithValue("$customer", customerId);
        command.Parameters.AddWithValue("$device", device.Id);
        command.Parameters.AddWithValue("$type", (int)type);
        command.Parameters.AddWithValue("$start", payload.StartDate);
        command.Parameters.AddWithValue("$end", payload.EndDate is null ? DBNull.Value : payload.EndDate);
        command.Parameters.AddWithValue("$status", (int)LicenseStatus.Active);
        command.Parameters.AddWithValue("$payload", signed.PayloadJson);
        command.Parameters.AddWithValue("$signature", signed.SignatureBase64);
        command.Parameters.AddWithValue("$created", UtcNow());
        return ExecuteInsertAndGetId(connection, transaction, command);
    }

    private static Device ReadDevice(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT Id, CustomerId, DeviceCode, HardwareFingerprint, DisplayName, FirstSeenUtc, IsActive
            FROM Devices WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("No se encontró el equipo.");
        return new Device(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
            reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4),
            DateTime.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            reader.GetInt64(6) == 1);
    }

    private static LicenseRecord ReadLicense(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT Id, LicenseUid, CustomerId, DeviceId, Type, StartDate, EndDate,
                   Status, SignedPayload, Signature, CreatedUtc
            FROM Licenses WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("No se encontró la licencia.");
        return new LicenseRecord(
            reader.GetInt64(0), reader.GetString(1), reader.GetInt64(2), reader.GetInt64(3),
            (LicenseType)reader.GetInt32(4),
            DateOnly.Parse(reader.GetString(5), CultureInfo.InvariantCulture),
            reader.IsDBNull(6) ? null : DateOnly.Parse(reader.GetString(6), CultureInfo.InvariantCulture),
            (LicenseStatus)reader.GetInt32(7), reader.GetString(8), reader.GetString(9),
            DateTime.Parse(reader.GetString(10), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
    }

    private static long NextDeviceNumber(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COALESCE(MAX(Id), 0) + 1 FROM Devices;";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static string ScalarString(SqliteConnection connection, SqliteTransaction transaction,
        string sql, string parameter, long value)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue(parameter, value);
        return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)
            ?? throw new InvalidOperationException("No se encontró el cliente asociado.");
    }



    private static long ExecuteInsertAndGetId(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        SqliteCommand insertCommand)
    {
        insertCommand.ExecuteNonQuery();
        using var idCommand = connection.CreateCommand();
        idCommand.Transaction = transaction;
        idCommand.CommandText = "SELECT last_insert_rowid();";
        return Convert.ToInt64(idCommand.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static string ReadFingerprint(JsonElement root)
    {
        if (!root.TryGetProperty("hardwareFingerprint", out var element)
            || element.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("La solicitud debe incluir hardwareFingerprint v2 como objeto.");

        var fingerprint = JsonSerializer.Deserialize<HardwareFingerprintSet>(
            element.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("La huella de hardware está vacía.");

        ValidateFingerprintSet(fingerprint);
        return JsonSerializer.Serialize(fingerprint, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
    }

    private static string NormalizeFingerprintForStorage(string fingerprint)
    {
        var value = fingerprint.Trim();
        if (value.StartsWith("{", StringComparison.Ordinal))
        {
            var parsed = JsonSerializer.Deserialize<HardwareFingerprintSet>(
                value, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("Huella v2 vacía.");
            ValidateFingerprintSet(parsed);
            return JsonSerializer.Serialize(parsed, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }
        return value.ToUpperInvariant();
    }

    private static void ValidateFingerprint(string fingerprint)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
            throw new ArgumentException("La huella de hardware es obligatoria.", nameof(fingerprint));

        if (fingerprint.Trim().Length == 64 && fingerprint.Trim().All(Uri.IsHexDigit))
            return; // Compatibilidad con registros manuales antiguos.

        try
        {
            var parsed = JsonSerializer.Deserialize<HardwareFingerprintSet>(
                fingerprint, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (parsed is null) throw new InvalidDataException();
            ValidateFingerprintSet(parsed);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            throw new ArgumentException("La huella debe ser un conjunto v2 válido de componentes SHA-256.", nameof(fingerprint), ex);
        }
    }

    private static void ValidateFingerprintSet(HardwareFingerprintSet fingerprint)
    {
        string[] allowed = ["machineGuid", "systemUuid", "baseboardSerial", "biosSerial"];
        if (fingerprint.Version != 2 || fingerprint.Components is null
            || fingerprint.Components.Count < 3
            || fingerprint.Components.Keys.Any(key => !allowed.Contains(key, StringComparer.Ordinal))
            || fingerprint.Components.Values.Any(value =>
                value.Length != 64 || !value.All(Uri.IsHexDigit)))
            throw new InvalidDataException("Huella v2 inválida: se requieren al menos tres componentes SHA-256 reconocidos.");
    }

    private static string? FindMatchingDeviceCode(
        SqliteConnection connection, SqliteTransaction transaction, string fingerprint)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT DeviceCode, HardwareFingerprint FROM Devices;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var stored = reader.GetString(1);
            if (FingerprintsMatch(stored, fingerprint))
                return reader.GetString(0);
        }
        return null;
    }

    private static bool FingerprintsMatch(string leftJson, string rightJson)
    {
        if (string.Equals(leftJson.Trim(), rightJson.Trim(), StringComparison.OrdinalIgnoreCase))
            return true;

        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var left = JsonSerializer.Deserialize<HardwareFingerprintSet>(leftJson, options);
            var right = JsonSerializer.Deserialize<HardwareFingerprintSet>(rightJson, options);
            if (left is null || right is null || left.Version != 2 || right.Version != 2)
                return false;

            var leftRequired = left.Components.Count >= 4 ? 3 : 2;
            var rightRequired = right.Components.Count >= 4 ? 3 : 2;
            var required = Math.Min(leftRequired, rightRequired);
            var matches = left.Components.Count(pair =>
                right.Components.TryGetValue(pair.Key, out var value)
                && string.Equals(pair.Value, value, StringComparison.OrdinalIgnoreCase));
            return matches >= required;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string RequiredString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidDataException($"La solicitud no contiene '{name}'.");
        return value.GetString()!.Trim();
    }

    private static string? OptionalString(JsonElement root, string name)
        => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static object DbValue(string? value)
        => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static string UtcNow() => DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
}
