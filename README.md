# RockolaNeon License Manager

Aplicación administrativa independiente para gestionar clientes, equipos, solicitudes de activación, licencias, rentas, pagos y reposiciones de RockolaNeon.

## Tecnología

- .NET 10 / Windows Forms.
- SQLite independiente de la base operativa del cliente RockolaNeon.
- Firma offline ECDSA P-256 + SHA-256.
- Clave privada protegida con Windows DPAPI (CurrentUser).
- Pruebas automatizadas para fechas de renta, gracia y validación de firmas.

## Rutas locales

- Base de datos: `%LOCALAPPDATA%\RockolaNeonLicenseManager\Data\rockolaneon_licenses.db`
- Clave privada protegida: `%LOCALAPPDATA%\RockolaNeonLicenseManager\Signing\signing-key.dpapi`
- Clave pública: `%LOCALAPPDATA%\RockolaNeonLicenseManager\Signing\verification-public-key.xml`

La clave privada no se guarda en Git ni se exporta a los clientes. La clave pública se puede exportar desde la pestaña **Licencias** para integrarla en la aplicación cliente. El License Manager debe ejecutarse bajo el mismo usuario de Windows que creó el par DPAPI.

## Compilar y probar

En Windows con .NET 10 SDK:

```powershell
dotnet restore RockolaNeon-LicenseManager.sln
dotnet build RockolaNeon-LicenseManager.sln --configuration Release
dotnet test RockolaNeon-LicenseManager.sln --configuration Release
```

GitHub Actions ejecuta restore, build y test en cada push a `main`.

## Flujo de activación offline

1. El cliente genera un JSON de solicitud con un identificador único y una huella SHA-256 de 64 caracteres hexadecimales.
2. El administrador importa la solicitud y la registra bajo el cliente correcto.
3. El administrador emite una licencia RENTAL o PERMANENT.
4. El License Manager exporta el archivo JSON firmado para enviarlo al cliente.
5. El cliente verifica la firma con la clave pública integrada en su ejecutable y valida la huella de hardware y las fechas.

El formato exacto está descrito en [docs/activation-file-format.md](docs/activation-file-format.md).

## Reglas de negocio acordadas

- Renta por meses calendario mediante `DateOnly.AddMonths`.
- Tres días naturales de gracia después del vencimiento, inclusive.
- La renovación anticipada suma meses al vencimiento vigente.
- Si la renta ya venció, la renovación comienza desde la fecha nueva indicada por el administrador.
- Las licencias permanentes no tienen fecha de vencimiento.
- Una reposición registra el equipo sustituto y marca la licencia anterior como reemplazada.
- Las revocaciones se registran administrativamente; una licencia offline no recibe una revocación remota inmediata.

## Seguridad del repositorio

Este repositorio puede permanecer público temporalmente. No subir claves privadas, bases SQLite, datos reales de clientes, pagos reales, respaldos de claves ni secretos. Los archivos locales de base de datos y material criptográfico están excluidos mediante `.gitignore`.