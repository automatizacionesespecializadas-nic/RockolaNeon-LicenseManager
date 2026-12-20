using System.Text.Json;
using RockolaNeon.LicenseManager.Models;

namespace RockolaNeon.LicenseManager.Services;

public static class HardwareFingerprintMatcher
{
    public static bool IsMatch(string storedFingerprint, string candidateFingerprint)
    {
        if (string.Equals(storedFingerprint.Trim(), candidateFingerprint.Trim(),
            StringComparison.OrdinalIgnoreCase))
            return true;

        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var stored = JsonSerializer.Deserialize<HardwareFingerprintSet>(storedFingerprint, options);
            var candidate = JsonSerializer.Deserialize<HardwareFingerprintSet>(candidateFingerprint, options);
            if (stored is null || candidate is null || stored.Version != 2 || candidate.Version != 2
                || stored.Components is null || candidate.Components is null)
                return false;

            var storedRequired = stored.Components.Count >= 4 ? 3 : 2;
            var candidateRequired = candidate.Components.Count >= 4 ? 3 : 2;
            var required = Math.Min(storedRequired, candidateRequired);
            var matches = stored.Components.Count(pair =>
                candidate.Components.TryGetValue(pair.Key, out var value)
                && string.Equals(pair.Value, value, StringComparison.OrdinalIgnoreCase));

            return matches >= required;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
