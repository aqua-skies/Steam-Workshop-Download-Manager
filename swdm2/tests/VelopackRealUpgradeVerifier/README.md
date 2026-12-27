# Real installed Velopack feed verifier

This standalone helper only checks and downloads an update for an **already real
installed** application. Its only package dependency is exactly Velopack 1.2.161.
It never installs, registers, applies updates, restarts an app, changes `sq.version`,
or creates synthetic installation state. No test locator or process override is used.

Build from the workspace root using the existing local package cache:

```powershell
dotnet restore swdm2/tests/VelopackRealUpgradeVerifier/VelopackRealUpgradeVerifier.csproj --artifacts-path swdm2/artifacts/velopack-real-upgrade-verifier-nov24 --source "$env:USERPROFILE/.nuget/packages" -p:NuGetAudit=false
dotnet publish swdm2/tests/VelopackRealUpgradeVerifier/VelopackRealUpgradeVerifier.csproj -c Release --artifacts-path swdm2/artifacts/velopack-real-upgrade-verifier-nov24 --no-restore
```

This publishes a Windows x64 self-contained single-file apphost. Trimming is
disabled. The optional single-file analyzer is disabled so building from cached
runtime packs does not require an uncached ILLink analyzer package.

After a separately authorized real installation, copy **only** the published
`VelopackRealUpgradeVerifier.exe` into that installation's real `current` directory.
Do not copy dependencies over product DLLs, launch via `dotnet helper.dll`, fabricate
version files, or point at an extracted portable ZIP.

Example future invocation (this command performs a real local-feed check/download):

```powershell
& "$installRoot/current/VelopackRealUpgradeVerifier.exe" $installRoot $feedDir $freshEvidenceDir '2.1.0-rc.1' '2.1.0-rc.3'
```

All three directories must be explicit absolute local paths without reparse-point
ancestry. The source feed must be outside the installation. Evidence must be
separate from both installation and source feed; use a fresh directory each run.
The helper requires `releases.win.json` and the advertised local package. It uses
`new WindowsVelopackLocator(null, null)` and rejects any mismatch in the real
installation root, nonportable status, full current SemVer, package directory, or
target full SemVer. It invokes the pinned `UpdateManager` with local feed path and
explicit `win` channel. Downloaded bytes are independently checked against the
asset's size and SHA256. Prerelease identifiers are preserved throughout.

`result.json` records locator paths, full versions, expected/actual size and hash,
downloaded package path, status, and failure details. It is created without
overwriting prior evidence. Stdout includes a fixed `REAL-UPGRADE-DOWNLOAD PASS`
summary and `DOWNLOADED-PACKAGE` path only after all checks pass. Failure exits 1,
invalid argument count exits 2, and Ctrl+C cancellation exits 130. Invalid or
unwritable evidence input may prevent a JSON report; stderr and nonzero exit remain.

This helper does **not** prove application or version flipping. A separately
authorized `Update.exe apply` and a fresh installed-app version/hash inspection
plus GUI acceptance are still required. Compilation alone does not prove that the
real locator recognizes the eventual installation; the first run must establish
that fact and fail rather than substituting simulated installation state.
