<!-- Backup before updating usage documentation; 2026-12-18 (Nicaragua) -->

# RockolaNeon License Manager

Aplicación administrativa independiente para gestionar clientes, equipos, solicitudes, licencias, rentas, pagos y reposiciones de RockolaNeon.

## Estado del proyecto

Repositorio inicializado. La implementación se realizará directamente sobre `main`, separada de la aplicación cliente RockolaNeon.

## Arquitectura acordada

- Aplicación Windows Forms sobre .NET 10.
- Base de datos SQLite independiente: `rockolaneon_licenses.db`.
- Licencias offline firmadas con ECDSA P-256 y SHA-256.
- La clave privada se genera y protege localmente mediante Windows DPAPI; nunca se almacena en este repositorio.
- La aplicación cliente integrará únicamente la clave pública para verificar firmas.
- Modalidades: renta por meses calendario y permanente.
- La renta tendrá tres días naturales de gracia posteriores a su vencimiento.
- El periodo de prueba del cliente será de 72 horas.

## Seguridad

No subir claves privadas, archivos de base de datos, datos personales reales, pagos reales ni secretos. Este repositorio puede permanecer público temporalmente.

## Desarrollo

La primera versión incorporará persistencia, modelos de dominio, generación/verificación de firmas y pantallas administrativas. La integración con el cliente RockolaNeon se hará en una etapa posterior y separada.
