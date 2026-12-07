# Update verification foundation (development only)

`src/Eits.Core/UpdateVerification.cs` verifies a future update offline. Nothing in the app uses it yet: there is no download, update channel, key provisioning, installer launch or UI.

- **Manifest:** bounded UTF-8 JSON, schema 1, with `schema`, `version`, `architecture`, `installer`, `length`, `sha256` and optional version-specific plain-text `notes`.
- **Signature:** detached RSA-PSS/SHA-256 over the exact manifest bytes. The caller supplies a trusted, pinned DER SubjectPublicKeyInfo — never a key delivered with the manifest.
- **Installer:** the exact installer stream is checked against the signed length and digest. A future install path must verify a private staged copy and prevent replacement between verification and launch.

`scripts/Verify-WindowsUpgrade.ps1` checks an in-place upgrade on an explicitly approved disposable Windows profile: two distinct pre-supplied installers, their independently expected SHA-256 digests, a sample lab file, and the `-DisposableWindowsProfile` switch. It checks replacement, both start-ups, per-user metadata and shortcuts, sample-file byte preservation and uninstall. It does not prove an arbitrary older lab opens in the new build, and it is not run by CI.
