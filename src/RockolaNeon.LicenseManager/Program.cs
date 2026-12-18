using RockolaNeon.LicenseManager.Data;
using RockolaNeon.LicenseManager.Security;
using RockolaNeon.LicenseManager.Services;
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

            // The signing key is created and protected locally for the current Windows user.
            var signingService = new LicenseSigningService();
            signingService.EnsureKeyPair();

            var management = new LicenseManagementService(database.DatabasePath, signingService);
            var queries = new LicenseQueryService(database.DatabasePath);

            Application.Run(new LicenseManagerForm(database, management, queries));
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
