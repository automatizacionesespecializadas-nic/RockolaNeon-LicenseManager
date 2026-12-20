# Formato de activación offline

RockolaNeon y License Manager intercambian archivos JSON UTF-8. La solicitud v2 incluye el nombre identificable de la PC y una huella compuesta por hashes SHA-256 de identificadores estables del equipo.

## Solicitud del cliente (v2)

```json
{
  "version": 2,
  "requestUid": "guid-generado-por-el-cliente",
  "computerName": "Rockonola-CAJA-PRINCIPAL",
  "deviceCode": "PENDING",
  "hardwareFingerprint": {
    "version": 2,
    "components": {
      "machineGuid": "64-caracteres-hexadecimales",
      "systemUuid": "64-caracteres-hexadecimales",
      "baseboardSerial": "64-caracteres-hexadecimales",
      "biosSerial": "64-caracteres-hexadecimales"
    }
  }
}
```

- `requestUid` es único por solicitud.
- `computerName` identifica visualmente la PC y usa el prefijo `Rockonola-`. Es informativo: cambiar el nombre de Windows no invalida por sí solo una licencia.
- Cada componente de `hardwareFingerprint.components` es un SHA-256 hexadecimal calculado sobre un identificador normalizado. No se incluyen los números de serie originales.
- Se requieren al menos tres componentes válidos. Cuando hay cuatro componentes, la coincidencia requiere tres; cuando hay tres, requiere dos. Esto tolera un cambio aislado de componente.
- License Manager asigna el código de equipo definitivo con el formato `Rockonola-000001`, `Rockonola-000002`, etc. Nunca se generan códigos nuevos con el prefijo histórico de pruebas.
- Al registrar la solicitud, License Manager usa `computerName` como nombre visible del equipo si el operador no introduce otro nombre.

## Respuesta de licencia

La respuesta conserva el sobre firmado `payloadJson` + `signature`. El payload firmado incluye `computerName`, el código `Rockonola-` y la huella v2 serializada. La firma se calcula sobre los bytes UTF-8 exactos de `payloadJson` usando ECDSA P-256 con SHA-256.

## Verificación en el cliente

1. Verificar la firma de los bytes exactos de `payloadJson` con la clave pública integrada en RockolaNeon.
2. Nunca confiar en una clave pública incluida dentro del archivo de licencia.
3. Deserializar la huella v2 y compararla con los componentes del PC actual usando la regla de coincidencia documentada.
4. Verificar fechas de inicio, vencimiento y los tres días calendario de gracia.
5. Rechazar firmas inválidas, payload alterado, versiones no compatibles, huellas que no coincidan y licencias fuera de vigencia.

La clave privada de firma permanece exclusivamente en License Manager, protegida localmente con Windows DPAPI. Nunca debe copiarse al repositorio ni distribuirse con el cliente.
