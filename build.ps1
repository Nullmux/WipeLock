# Builds WipeLock.exe with the C# compiler that ships with Windows (.NET Framework 4),
# then packs the portable zip into dist\. No SDK or install needed.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }

if (-not (Test-Path WipeLock.ico)) { & .\make-icon.ps1 }

& $csc /nologo /target:winexe /optimize /win32icon:WipeLock.ico /out:WipeLock.exe WipeLock.cs
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

New-Item -ItemType Directory -Force dist | Out-Null
$zip = "dist\WipeLock-portable.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path WipeLock.exe, README.md, LICENSE -DestinationPath $zip
"Built WipeLock.exe and $zip"
