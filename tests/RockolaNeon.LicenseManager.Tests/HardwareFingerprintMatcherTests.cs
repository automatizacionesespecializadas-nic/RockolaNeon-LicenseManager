using System.Text.Json;
using RockolaNeon.LicenseManager.Models;
using RockolaNeon.LicenseManager.Services;
using Xunit;

namespace RockolaNeon.LicenseManager.Tests;

public sealed class HardwareFingerprintMatcherTests
{
    [Fact]
    public void IsMatch_ThreeComponents_AllowsOneChangedComponent()
    {
        var stored = Create(("machineGuid", "A"), ("systemUuid", "B"), ("baseboardSerial", "C"));
        var current = Create(("machineGuid", "A"), ("systemUuid", "B"), ("baseboardSerial", "X"));

        Assert.True(HardwareFingerprintMatcher.IsMatch(stored, current));
    }

    [Fact]
    public void IsMatch_FourComponents_RequiresThreeMatches()
    {
        var stored = Create(("machineGuid", "A"), ("systemUuid", "B"),
            ("baseboardSerial", "C"), ("biosSerial", "D"));
        var current = Create(("machineGuid", "A"), ("systemUuid", "B"),
            ("baseboardSerial", "X"), ("biosSerial", "Y"));

        Assert.False(HardwareFingerprintMatcher.IsMatch(stored, current));
    }

    [Fact]
    public void IsMatch_FourComponents_AcceptsThreeMatches()
    {
        var stored = Create(("machineGuid", "A"), ("systemUuid", "B"),
            ("baseboardSerial", "C"), ("biosSerial", "D"));
        var current = Create(("machineGuid", "A"), ("systemUuid", "B"),
            ("baseboardSerial", "C"), ("biosSerial", "X"));

        Assert.True(HardwareFingerprintMatcher.IsMatch(stored, current));
    }

    private static string Create(params (string Key, string Value)[] entries)
    {
        var components = entries.ToDictionary(
            item => item.Key,
            item => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(item.Value))));
        return JsonSerializer.Serialize(new HardwareFingerprintSet(2, components),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    }
}
