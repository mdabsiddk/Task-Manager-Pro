<#
.SYNOPSIS
    Builds the GitHub release assets into .\dist :
      TaskManagerPro-Setup.exe   single-file installer (one UAC prompt)
      TaskManagerPro.zip         package: TaskManagerPro.exe + install.bat + uninstall.bat
      SHA256SUMS.txt             checksums (install.ps1 verifies the download with it)
      RELEASE_NOTES.md           text for the GitHub release page

    The version comes from the VERSION file, the one place where it is set.

    Code signing: Windows Smart App Control only runs programs signed with a certificate from a
    trusted provider. With such a certificate in the Windows certificate store, pass its thumbprint
    (-SignThumbprint, or the TMP_SIGN_THUMBPRINT environment variable) and the program and the setup
    are signed and time-stamped. Without one they are built unsigned.

.EXAMPLE
    .\tools\make-release.ps1

    Used by .github\workflows\release.yml; works the same on any Windows PC (no SDK needed).
#>
param(
    [string]$SignThumbprint = $env:TMP_SIGN_THUMBPRINT,
    [string]$TimestampServer = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'

function Protect-File($file) {
    if (-not $SignThumbprint) { return }
    $cert = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My -CodeSigningCert | Where-Object Thumbprint -eq $SignThumbprint | Select-Object -First 1
    if (-not $cert) { throw "No code-signing certificate with thumbprint $SignThumbprint in the Windows certificate store." }
    $signed = Set-AuthenticodeSignature -FilePath $file -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $TimestampServer
    if (-not $signed.SignerCertificate) { throw "Signing $file failed: $($signed.StatusMessage)" }
    if ($signed.Status -ne 'Valid') { Write-Warning "$(Split-Path -Leaf $file): signed, but this PC does not trust the certificate ($($signed.Status))." }
    Write-Host "   signed: $(Split-Path -Leaf $file)"
}

$root = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw '.NET Framework 4.x C# compiler (csc.exe) not found.' }

$Version = (Get-Content -Raw (Join-Path $root 'VERSION')).Trim()
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "The VERSION file must contain a version like 2.3.0 (got '$Version')." }
Write-Host "== Task Manager Pro ${Version}: release build"

# ---- 1. The program ----
& cmd.exe /c "`"$root\build.bat`" /quiet"
if ($LASTEXITCODE -ne 0) { throw 'build.bat failed.' }
Protect-File (Join-Path $root 'build\TaskManagerPro.exe')

# ---- 2. Package folder ----
$dist = Join-Path $root 'dist'
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$pkg = Join-Path $dist 'TaskManagerPro'
New-Item -ItemType Directory -Path $pkg | Out-Null
Copy-Item (Join-Path $root 'build\TaskManagerPro.exe'), (Join-Path $root 'build\TaskManagerPro.exe.config'), (Join-Path $root 'LICENSE') $pkg
foreach ($bat in 'install.bat', 'uninstall.bat') {
    # Batch files need CRLF line endings, whatever git did on checkout.
    $text = [IO.File]::ReadAllText((Join-Path $root $bat)) -replace "`r?`n", "`r`n"
    [IO.File]::WriteAllText((Join-Path $pkg $bat), $text, (New-Object Text.UTF8Encoding $false))
}
$readme = @"
Task Manager Pro $Version
=========================

Install:    double-click install.bat  (answer Yes to the Windows prompt)
Uninstall:  Settings > Apps > Installed apps > Task Manager Pro > Uninstall
Emergency:  Start menu > "Task Manager Pro - Restore all apps"

Free and open source - MIT License (see LICENSE).
Developer: Md. Abu Bakar - https://mdabsiddk.dev - mdabsiddk@gmail.com
https://github.com/mdabsiddk/Task-Manager-Pro
"@
[IO.File]::WriteAllText((Join-Path $pkg 'README.txt'), ($readme -replace "`r?`n", "`r`n"))

# ---- 3. ZIP ----
Compress-Archive -Path $pkg -DestinationPath (Join-Path $dist 'TaskManagerPro.zip')

# ---- 4. Single-file setup (package embedded as resources "pkg/<file>") ----
$versionFile = Join-Path $dist 'SetupVersion.cs'
@"
using System.Reflection;
[assembly: AssemblyTitle("Task Manager Pro Setup")]
[assembly: AssemblyProduct("Task Manager Pro")]
[assembly: AssemblyDescription("Installs Task Manager Pro")]
[assembly: AssemblyCompany("Md. Abu Bakar")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Md. Abu Bakar (mdabsiddk) - MIT License")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
"@ | Set-Content -Path $versionFile -Encoding UTF8

$resources = foreach ($f in 'TaskManagerPro.exe', 'TaskManagerPro.exe.config', 'install.bat', 'uninstall.bat') {
    "-resource:$(Join-Path $pkg $f),pkg/$f"
}
& $csc -nologo -target:exe -optimize+ -platform:anycpu `
    "-out:$(Join-Path $dist 'TaskManagerPro-Setup.exe')" `
    "-win32manifest:$(Join-Path $root 'setup\setup.manifest')" `
    "-win32icon:$(Join-Path $root 'assets\app.ico')" `
    $resources (Join-Path $root 'setup\Setup.cs') $versionFile | Where-Object { $_ -notmatch 'C# 5|newer versions|no longer the latest|fwlink|^\s*$' }
if ($LASTEXITCODE -ne 0) { throw 'Building TaskManagerPro-Setup.exe failed.' }
Protect-File (Join-Path $dist 'TaskManagerPro-Setup.exe')
Remove-Item $versionFile, $pkg -Recurse -Force

# ---- 5. Checksums ----
$sums = foreach ($f in 'TaskManagerPro-Setup.exe', 'TaskManagerPro.zip') {
    '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 (Join-Path $dist $f)).Hash.ToLowerInvariant(), $f
}
[IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'), (($sums -join "`n") + "`n"))

# ---- 6. Release notes, with this version's part of CHANGELOG.md ----
$repo = 'mdabsiddk/Task-Manager-Pro'
$changes = ''
$section = [regex]::Match((Get-Content -Raw -Encoding UTF8 (Join-Path $root 'CHANGELOG.md')), "(?ms)^## $([regex]::Escape($Version))\b[^\n]*\n(.*?)(?=^## |\z)")
if ($section.Success -and $section.Groups[1].Value.Trim()) { $changes = "### What's new`n`n" + $section.Groups[1].Value.Trim() + "`n`n" }
@"
## Task Manager Pro $Version

$($changes)A Windows 11 style task manager that can limit how much **CPU, memory, disk and network** each app may use. Limits stay active after the app is closed.

**Free and open source** ([MIT License](https://github.com/$repo/blob/main/LICENSE)): no subscription, no fees.

### Install

**Option 1: one command** (PowerShell):
``````powershell
irm https://raw.githubusercontent.com/$repo/main/install.ps1 | iex
``````

**Option 2: download:** [TaskManagerPro-Setup.exe](https://github.com/$repo/releases/latest/download/TaskManagerPro-Setup.exe). Double-click it and answer **Yes**.

**Option 3: ZIP:** [TaskManagerPro.zip](https://github.com/$repo/releases/latest/download/TaskManagerPro.zip). Extract it and double-click ``install.bat``.

> Windows SmartScreen may warn because the file is new and not code-signed: click **More info → Run anyway**.
> Checksums are in ``SHA256SUMS.txt``.

### Uninstall
Use **Settings → Apps → Installed apps → Task Manager Pro → Uninstall**, or run:
``````powershell
irm https://raw.githubusercontent.com/$repo/main/uninstall.ps1 | iex
``````

Requirements: Windows 10 / 11 (64-bit recommended). Nothing else to install.

### Code signing policy
Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/). The application is being made; **this release is not signed yet**. [Code signing policy](https://github.com/$repo#code-signing-policy) · [Privacy policy](https://github.com/$repo/blob/main/PRIVACY.md)

Developed by **Md. Abu Bakar**: [Website](https://mdabsiddk.dev/) · [GitHub](https://github.com/mdabsiddk) · [LinkedIn](https://www.linkedin.com/in/absiddk/) · [Facebook](https://www.facebook.com/mdabubakarpage/) · mdabsiddk@gmail.com
"@ | Set-Content -Path (Join-Path $dist 'RELEASE_NOTES.md') -Encoding UTF8

Write-Host "== Done:"
Get-ChildItem $dist | ForEach-Object { '   {0,-28} {1,10:N0} bytes' -f $_.Name, $_.Length }
