// Backup before CRUD implementation. Original file: src/RockolaNeon.LicenseManager/Program.cs
// Backup date: 2026-12-18 (Nicaragua)

using RockolaNeon.LicenseManager.Data;
using RockolaNeon.LicenseManager.Security;
using RockolaNeon.LicenseManager.UI;

namespace RockolaNeon.LicenseManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        try
        {
            var database = new LicenseDatabase();
            database.Initialize();

            // Ensure the signing key exists locally. Private key material never enters the repository.
            var signingService = new LicenseSigningService();
            signingService.EnsureKeyPair();

            Application.Run(new LicenseManagerForm(database));
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"No fue posible iniciar RockolaNeon License Manager.\n\n{ex.Message}",
                "Error de inicialización",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
