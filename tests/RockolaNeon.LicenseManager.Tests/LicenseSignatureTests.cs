using Xunit;
using System.Security.Cryptography;
using RockolaNeon.LicenseManager.Security;

namespace RockolaNeon.LicenseManager.Tests;

public sealed class LicenseSignatureTests
{
    [Fact]
    public void Verify_AcceptsUnmodifiedSignedPayload()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        const string payload = "{\"licenseUid\":\"test-001\",\"type\":\"RENTAL\"}";
        var signature = Convert.ToBase64String(
            key.SignData(System.Text.Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256));
        var publicKey = key.ExportSubjectPublicKeyInfoPem();

        Assert.True(LicenseSigningService.Verify(payload, signature, publicKey));
    }

    [Fact]
    public void Verify_RejectsModifiedPayload()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        const string payload = "{\"licenseUid\":\"test-001\",\"type\":\"RENTAL\"}";
        var signature = Convert.ToBase64String(
            key.SignData(System.Text.Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256));
        var publicKey = key.ExportSubjectPublicKeyInfoPem();

        Assert.False(LicenseSigningService.Verify(
            payload.Replace("RENTAL", "PERMANENT", StringComparison.Ordinal),
            signature,
            publicKey));
    }
}
