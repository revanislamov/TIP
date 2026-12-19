# Builds data\vendors.txt from IEEE CSV files that are already on this computer (data\mac-raw).
# The result is ignored by Git: the IEEE pages do not state redistribution terms.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$files = Get-ChildItem "$root\data\mac-raw\*.csv"
if (-not $files) { throw 'No CSV files in data\mac-raw.' }
$names = New-Object 'System.Collections.Generic.SortedDictionary[string,string]' ([StringComparer]::Ordinal)
foreach ($file in $files) {
    foreach ($row in Import-Csv $file.FullName -Encoding UTF8) {
        $prefix = $row.Assignment.Trim().ToUpperInvariant()
        $name = ($row.'Organization Name' -replace '\s+', ' ').Trim()
        if ($prefix -notmatch '^([0-9A-F]{6}|[0-9A-F]{7}|[0-9A-F]{9})$' -or -not $name -or $name -eq 'IEEE Registration Authority') { continue }
        if (-not $names.ContainsKey($prefix)) { $names.Add($prefix, $name) }
    }
}
$out = New-Object Text.StringBuilder
[void]$out.Append("# MAC prefix, tab, company. Built from the IEEE Registration Authority public listings.`n")
foreach ($n in $names.GetEnumerator()) { [void]$out.Append($n.Key).Append("`t").Append($n.Value).Append("`n") }
[IO.File]::WriteAllText("$root\data\vendors.txt", $out.ToString())
"$($names.Count) prefixes written to data\vendors.txt"
