# Creates release\TIP-Source-<version>.zip for the move to Linux. It is a fresh clone, so it has the Git
# history and only committed files: no bin, obj, release, raw MAC files, databases, settings or tokens.
# -Verify extracts the ZIP into an empty folder, builds it and runs the platform-independent tests.
param([switch]$Verify)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$env:Path += ";$env:ProgramFiles\dotnet;$env:ProgramFiles\Git\cmd"
$version = ([xml][IO.File]::ReadAllText("$root\Directory.Build.props")).Project.PropertyGroup.Version
$zip = "$root\release\TIP-Source-$version.zip"
$work = Join-Path ([IO.Path]::GetTempPath()) ('tip-source-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Force "$root\release", $work)

try {
    if (& git -C $root status --porcelain) { Write-Warning 'There are uncommitted changes. They are not in the ZIP.' }
    & git clone --quiet --no-hardlinks $root "$work\TIP"
    if ($LASTEXITCODE) { throw 'git clone failed.' }
    & git -C "$work\TIP" remote remove origin   # it is a path on this computer
    Remove-Item "$work\TIP\.git\logs" -Recurse -Force -ErrorAction SilentlyContinue # the same path is in the logs

    # ZipFile keeps the hidden .git folder; Compress-Archive does not.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        foreach ($f in Get-ChildItem "$work\TIP" -Recurse -File -Force) {
            $name = $f.FullName.Substring($work.Length + 1).Replace('\', '/') # forward slashes for Linux
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $name, 'Optimal')
        }
    }
    finally { $archive.Dispose() }
    "Created $zip"

    if ($Verify) {
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, "$work\check")
        Push-Location "$work\check\TIP"
        try {
            & git status --short
            & dotnet build Tip.slnx --nologo -v quiet
            if ($LASTEXITCODE) { throw 'The extracted source does not build.' }
            & dotnet test tests/Tip.Tests --no-build --nologo
            if ($LASTEXITCODE) { throw 'The tests of the extracted source failed.' }
            'The extracted source builds and its tests pass.'
        }
        finally { Pop-Location }
    }
}
finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
