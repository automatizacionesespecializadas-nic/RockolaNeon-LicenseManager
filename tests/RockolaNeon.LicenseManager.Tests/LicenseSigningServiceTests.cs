using RockolaNeon.LicenseManager.Security;
using Xunit;

namespace RockolaNeon.LicenseManager.Tests;

public sealed class LicenseSigningServiceTests
{
    [Fact]
    public void ExportedPublicKey_VerifiesOriginalSampleSignature()
    {
        // This legacy v1 sample is used only to prove that the exported public key
        // matches the License Manager private key. It is not a production license
        // and is rejected by the RockolaNeon v2 client contract.
        const string publicKeyPem = """
            -----BEGIN PUBLIC KEY-----
            MFkwEwYHKoZIzj0DAQcDQgAERVxJc8mW+GLjGY158fBocwCPRrD4
            hGm87d6n9vlLR4VeMLGXbD7UXvoG5MetWu8RG4oo4tmd2rbK38qAAzyceQ==
            -----END PUBLIC KEY-----
            """;

        const string payloadJson = """{"version":1,"licenseUid":"6b3bd1e9f2c5482283bc50688185a777","customerCode":"CLI-E4DF13C5","deviceCode":"DVR-000002","hardwareFingerprint":"0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF","type":"RENTAL","startDate":"2026-12-18","endDate":"2027-01-18","issuedUtc":"2026-12-18T23:26:59.0354620Z"}""";
        const string signature = "u2kWOSwBfkWp8239n38nZlaX2gL9gLw4mB2wer9aHVtzz1WbtW3vs4EScYeNMObjmhcRZIKIkAgPAY4t/CYgTA==";

        Assert.True(LicenseSigningService.Verify(payloadJson, signature, publicKeyPem));
    }
}
