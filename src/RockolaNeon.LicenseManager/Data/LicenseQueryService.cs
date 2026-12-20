using System.Data;
using Microsoft.Data.Sqlite;

namespace RockolaNeon.LicenseManager.Data;

public sealed class LicenseQueryService
{
    private readonly string _connectionString;

    public LicenseQueryService(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWrite
        }.ToString();
    }

    public DataTable GetTable(string section)
    {
        var sql = section switch
        {
            "Clientes" => """
                SELECT Id, CustomerCode AS Codigo, Name AS Cliente, Phone AS Telefono,
                       Email AS Correo, Notes AS Notas, CreatedUtc AS Registrado
                FROM Customers ORDER BY Name;
                """,
            "Equipos" => """
                SELECT d.Id, d.DeviceCode AS Equipo, c.CustomerCode AS Cliente,
                       c.Name AS NombreCliente, d.DisplayName AS NombrePC,
                       d.HardwareFingerprint AS Huella, d.IsActive AS Activo,
                       d.FirstSeenUtc AS Registrado
                FROM Devices d JOIN Customers c ON c.Id = d.CustomerId
                ORDER BY d.Id DESC;
                """,
            "Solicitudes" => """
                SELECT Id, RequestUid AS Solicitud, DeviceCode AS Equipo,
                       json_extract(RequestJson, '$.computerName') AS NombrePC,
                       HardwareFingerprint AS Huella, ReceivedUtc AS Recibida,
                       Status AS Estado, RequestJson AS Contenido
                FROM ActivationRequests ORDER BY Id DESC;
                """,
            "Licencias" => """
                SELECT l.Id, l.LicenseUid AS Licencia, c.CustomerCode AS Cliente,
                       c.Name AS NombreCliente, d.DeviceCode AS Equipo,
                       CASE l.Type WHEN 1 THEN 'RENTA' ELSE 'PERMANENTE' END AS Modalidad,
                       l.StartDate AS Inicio, l.EndDate AS Vence,
                       CASE
                           WHEN l.Status = 1 AND l.Type = 1
                                AND date('now','localtime') > date(l.EndDate, '+3 day') THEN 'VENCIDA'
                           WHEN l.Status = 1 AND l.Type = 1
                                AND date('now','localtime') > date(l.EndDate) THEN 'EN GRACIA'
                           WHEN l.Status = 1 THEN 'ACTIVA'
                           WHEN l.Status = 2 THEN 'VENCIDA'
                           WHEN l.Status = 3 THEN 'REVOCADA'
                           ELSE 'REEMPLAZADA' END AS Estado,
                       l.Signature AS Firma
                FROM Licenses l
                JOIN Customers c ON c.Id = l.CustomerId
                JOIN Devices d ON d.Id = l.DeviceId
                ORDER BY l.Id DESC;
                """,
            "Pagos" => """
                SELECT p.Id, c.CustomerCode AS Cliente, c.Name AS NombreCliente,
                       printf('%.2f', p.AmountMinor / 100.0) AS Monto,
                       p.Currency AS Moneda, p.PaidOn AS Fecha,
                       p.Method AS Metodo, p.Reference AS Referencia, p.Notes AS Notas
                FROM Payments p JOIN Customers c ON c.Id = p.CustomerId
                ORDER BY p.Id DESC;
                """,
            "Reposiciones" => """
                SELECT r.Id, old.DeviceCode AS EquipoAnterior, new.DeviceCode AS EquipoNuevo,
                       r.Reason AS Motivo,
                       CASE r.IsWarrantyReplacement WHEN 1 THEN 'SI' ELSE 'NO' END AS Garantia,
                       r.CreatedUtc AS Fecha
                FROM Replacements r
                JOIN Devices old ON old.Id = r.PreviousDeviceId
                JOIN Devices new ON new.Id = r.ReplacementDeviceId
                ORDER BY r.Id DESC;
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(section))
        };

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var table = new DataTable(section);
        table.Load(reader);
        return table;
    }
}
