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

        var hasPrivate = File.Exists(_privateKeyPath);
        var hasPublic = File.Exists(_publicKeyPath);

        if (hasPrivate != hasPublic)
            throw new InvalidOperationException(
                "El par de claves está incompleto. No se generará otra clave automáticamente porque invalidaría las licencias emitidas. Restaure el respaldo de claves.");

        if (hasPrivate)
        {
            ValidateExistingKeyPair();
            return;
        }

        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var privateBytes = ecdsa.ExportPkcs8PrivateKey();
        byte[]? protectedBytes = null;
        try
        {
            protectedBytes = ProtectedData.Protect(
                privateBytes,
                optionalEntropy: null,
                scope: DataProtectionScope.CurrentUser);

            File.WriteAllBytes(_privateKeyPath, protectedBytes);
            File.WriteAllText(_publicKeyPath, ecdsa.ExportSubjectPublicKeyInfoPem(), Encoding.UTF8);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateBytes);
            if (protectedBytes is not null)
                CryptographicOperations.ZeroMemory(protectedBytes);
        }
    }

    private void ValidateExistingKeyPair()
    {
        var protectedBytes = File.ReadAllBytes(_privateKeyPath);
        byte[]? privateBytes = null;
        try
        {
            privateBytes = ProtectedData.Unprotect(
                protectedBytes,
                optionalEntropy: null,
                scope: DataProtectionScope.CurrentUser);

            using var privateKey = ECDsa.Create();
            privateKey.ImportPkcs8PrivateKey(privateBytes, out _);

            using var publicKey = ECDsa.Create();
            publicKey.ImportFromPem(File.ReadAllText(_publicKeyPath, Encoding.UTF8));

            var privatePublicBytes = privateKey.ExportSubjectPublicKeyInfo();
            var storedPublicBytes = publicKey.ExportSubjectPublicKeyInfo();
            try
            {
                if (!CryptographicOperations.FixedTimeEquals(privatePublicBytes, storedPublicBytes))
                    throw new CryptographicException("La clave pública no corresponde a la clave privada protegida.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(privatePublicBytes);
                CryptographicOperations.ZeroMemory(storedPublicBytes);
            }
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                "No se pudo validar el par de claves de firma. Se detuvo el inicio para proteger las licencias ya emitidas.",
                ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
            if (privateBytes is not null)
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

            var canonicalPayload = JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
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
        catch (ArgumentException)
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
