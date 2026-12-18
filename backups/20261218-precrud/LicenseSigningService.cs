// Backup before key-pair integrity validation. Backup date: 2026-12-18 (Nicaragua)

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RockolaNeon.LicenseManager.Models;

namespace RockolaNeon.LicenseManager.Security;

public sealed class LicenseSigningService
{
    private readonly string _keyDirectory;
    private readonly string _privateKeyPath;
    private readonly string _publicKeyPath;

    public LicenseSigningService()
    {
        _keyDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RockolaNeonLicenseManager",
            "Signing");

        _privateKeyPath = Path.Combine(_keyDirectory, "signing-key.dpapi");
        _publicKeyPath = Path.Combine(_keyDirectory, "verification-public-key.xml");
    }

    public void EnsureKeyPair()
    {
        Directory.CreateDirectory(_keyDirectory);

        if (File.Exists(_privateKeyPath) && File.Exists(_publicKeyPath))
            return;

        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var privateBytes = ecdsa.ExportPkcs8PrivateKey();
        try
        {
            var protectedBytes = ProtectedData.Protect(
                privateBytes,
                optionalEntropy: null,
                scope: DataProtectionScope.CurrentUser);

            File.WriteAllBytes(_privateKeyPath, protectedBytes);
            File.WriteAllText(_publicKeyPath, ecdsa.ExportSubjectPublicKeyInfoPem(), Encoding.UTF8);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateBytes);
        }
    }

    public (string PayloadJson, string SignatureBase64) Sign(LicensePayload payload)
    {
        EnsureKeyPair();

        var protectedBytes = File.ReadAllBytes(_privateKeyPath);
        var privateBytes = ProtectedData.Unprotect(
            protectedBytes,
            optionalEntropy: null,
            scope: DataProtectionScope.CurrentUser);

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportPkcs8PrivateKey(privateBytes, out _);

            var canonicalPayload = JsonSerializer.Serialize(payload);
            var data = Encoding.UTF8.GetBytes(canonicalPayload);
            var signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);
            return (canonicalPayload, Convert.ToBase64String(signature));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateBytes);
            CryptographicOperations.ZeroMemory(protectedBytes);
        }
    }

    public static bool Verify(string payloadJson, string signatureBase64, string publicKeyPem)
    {
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(publicKeyPem);
            return ecdsa.VerifyData(
                Encoding.UTF8.GetBytes(payloadJson),
                Convert.FromBase64String(signatureBase64),
                HashAlgorithmName.SHA256);
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public string ExportPublicKeyPem()
    {
        EnsureKeyPair();
        return File.ReadAllText(_publicKeyPath, Encoding.UTF8);
    }
}
