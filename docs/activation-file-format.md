# Offline activation file format

The License Manager exchanges two UTF-8 JSON files with the RockolaNeon client. Files may be sent through WhatsApp or another agreed channel.

## Client request

Minimum accepted structure:

```json
{
  "requestUid": "a-guid-created-by-the-client",
  "deviceCode": "PENDING",
  "hardwareFingerprint": "64 hexadecimal characters representing SHA-256"
}
```

- `requestUid` must be unique for each request.
- `hardwareFingerprint` must be exactly 64 hexadecimal characters.
- `deviceCode` is optional. The manager assigns the official `DVR-000001` style code when the request is registered to a customer.
- Additional client metadata may be included; the manager stores the complete original request JSON.

## License response

The License Manager exports a JSON envelope:

```json
{
  "payloadJson": "{\"version\":1,\"licenseUid\":\"unique-license-id\",\"customerCode\":\"customer-code\",\"deviceCode\":\"DVR-000001\",\"hardwareFingerprint\":\"64 hexadecimal characters\",\"type\":\"RENTAL\",\"startDate\":\"2026-12-18\",\"endDate\":\"2027-01-18\",\"issuedUtc\":\"2026-12-18T12:00:00.0000000Z\"}",
  "signature": "base64-encoded-ECDSA-P256-signature"
}
```

For a permanent license, `type` is `PERMANENT` and `endDate` is `null`.

## Client verification requirements

1. Read the `payloadJson` string and verify its exact UTF-8 bytes against `signature` using ECDSA P-256 with SHA-256. Do not parse and reserialize it before signature verification.
2. Use only the public key embedded in the signed client application. Never trust a public key supplied inside the license file.
3. After the signature succeeds, parse `payloadJson` and compare its hardware fingerprint with the fingerprint calculated on the current PC.
4. Check the start date and, for rental licenses, the end date plus the agreed three calendar days of grace.
5. Reject altered payloads, invalid signatures, unsupported versions, mismatched fingerprints, and licenses outside their validity period.

The manager's private signing key is protected locally with Windows DPAPI and must never be copied into this repository or distributed to customers.
