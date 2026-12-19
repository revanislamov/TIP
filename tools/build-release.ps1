# Builds release\: installer, portable ZIP, source ZIP and SHA256SUMS.txt.
# Needs the .NET 10 SDK, Git and Inno Setup 6. Commit your work first: the source ZIP is made from Git.
param([switch]$SkipSource)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$env:Path += ";$env:ProgramFiles\dotnet;$env:ProgramFiles\Git\cmd"
$version = ([xml][IO.File]::ReadAllText("$root\Directory.Build.props")).Project.PropertyGroup.Version
$release = "$root\release"
$stage = Join-Path ([IO.Path]::GetTempPath()) ('tip-release-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Force $release)

$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe" |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 was not found.' }

try {
    & dotnet publish "$root\src\Tip.Desktop.Windows" -c Release -o "$stage\TIP" -p:DebugType=none --nologo -v quiet
    if ($LASTEXITCODE) { throw 'The publish step failed.' }
    Remove-Item "$stage\TIP\*.pdb"   # 105 MB of native debug symbols
    Copy-Item "$root\LICENSE", "$root\THIRD_PARTY_NOTICES.md" "$stage\TIP"
    Copy-Item "$root\licenses" "$stage\TIP" -Recurse

    & $iscc /Qp "/DVersion=$version" "/DSource=$stage\TIP" "/DOutput=$release" "$root\installer\tip.iss"
    if ($LASTEXITCODE) { throw 'The installer step failed.' }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $portable = "$release\TIP-Portable-$version.zip"
    if (Test-Path -LiteralPath $portable) { Remove-Item -LiteralPath $portable }
    [IO.Compression.ZipFile]::CreateFromDirectory("$stage\TIP", $portable, 'Optimal', $true)
}
finally { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue }

if (-not $SkipSource) { & "$PSScriptRoot\make-source-zip.ps1" }

$names = "TIP-Setup-$version.exe", "TIP-Portable-$version.zip", "TIP-Source-$version.zip" | Where-Object { Test-Path -LiteralPath "$release\$_" }
$lines = foreach ($n in $names) { (Get-FileHash -LiteralPath "$release\$n" -Algorithm SHA256).Hash.ToLowerInvariant() + "  $n" }
[IO.File]::WriteAllText("$release\SHA256SUMS.txt", ($lines -join "`n") + "`n")
Get-ChildItem $release -File | Select-Object Name, Length
