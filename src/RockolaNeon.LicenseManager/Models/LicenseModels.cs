namespace RockolaNeon.LicenseManager.Models;

public enum LicenseType
{
    Rental = 1,
    Permanent = 2
}

public enum LicenseStatus
{
    Active = 1,
    Expired = 2,
    Revoked = 3,
    Replaced = 4
}

public sealed record Customer(
    long Id,
    string CustomerCode,
    string Name,
    string? Phone,
    string? Email,
    string? Notes,
    DateTime CreatedUtc);

public sealed record HardwareFingerprintSet(
    int Version,
    Dictionary<string, string> Components);

public sealed record Device(
    long Id,
    long CustomerId,
    string DeviceCode,
    string HardwareFingerprint,
    string? DisplayName,
    DateTime FirstSeenUtc,
    bool IsActive);

public sealed record LicenseRecord(
    long Id,
    string LicenseUid,
    long CustomerId,
    long DeviceId,
    LicenseType Type,
    DateOnly StartDate,
    DateOnly? EndDate,
    LicenseStatus Status,
    string SignedPayload,
    string Signature,
    DateTime CreatedUtc);

public sealed record LicensePayload(
    int Version,
    string LicenseUid,
    string CustomerCode,
    string DeviceCode,
    string ComputerName,
    string HardwareFingerprint,
    string Type,
    string StartDate,
    string? EndDate,
    string IssuedUtc);
