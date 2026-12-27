# DL-1 real process termination verifier

This standalone integration verifier uses the production `HttpSegmentDownloader`,
`JsonResumeStore`, and default `OffsetFileWriter`. It changes no production seams.
The parent hosts only a loopback Kestrel Range endpoint with a stable ETag and a
deterministic 8 MiB payload. No public network or user files are used.

The first download runs in a separate `dotnet` process. The parent waits for a
persisted resume table containing both completed and unfinished segments, calls
`Kill(entireProcessTree: true)` on that process, and confirms its exit. It retains
the metadata before and after termination and checks the completed segment bytes
directly after process exit. A second process resumes the same destination with
the known `ExpectedSha256`. The parent separately verifies the whole file SHA256
and size, confirms resume metadata removal, and checks recorded HTTP ranges:
unfinished segments must be requested, and completed segments may receive only
the production 16-byte join overlap, never a full redownload.

Run from the repository's `swdm2` directory, using a fresh independent output
directory to avoid interfering with other test runs:

```powershell
dotnet restore tests/Dl1ProcessKillVerifier/Dl1ProcessKillVerifier.csproj --artifacts-path artifacts/dl1-process-kill --source "$env:USERPROFILE/.nuget/packages" -p:NuGetAudit=false
dotnet build tests/Dl1ProcessKillVerifier/Dl1ProcessKillVerifier.csproj --artifacts-path artifacts/dl1-process-kill --no-restore
dotnet artifacts/dl1-process-kill/bin/Dl1ProcessKillVerifier/debug/Dl1ProcessKillVerifier.dll
```

The restore command uses only the local package cache; dependencies must already
be cached. Every run creates a unique `evidence/<guid>` directory beside the
verifier output. Success exits 0; failure exits 1 and retains diagnostics. Evidence
includes process IDs, confirmed termination, worker output, before/after resume
metadata, all phase-tagged request ranges, and final payload/hash. The parent has
a 60-second run deadline and cleans up only the child processes it created.

This proves recovery from an abruptly terminated downloader process on the local
filesystem. It does not simulate power loss, storage hardware failure, public
Steam/CDN behavior, or every possible instruction-level termination point.
