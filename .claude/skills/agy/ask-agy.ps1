<#
Sends one prompt to Gemini Neon through the Antigravity CLI (agy).
Keep this file ASCII-only: Windows PowerShell 5.1 misreads UTF-8 without a BOM.

Exit codes: 0 ok, 1 other failure, 2 bad arguments, 3 timeout, 4 empty output,
            5 sign-in needed, 6 quota exhausted
#>
param(
    [string]$Prompt,
    [string]$PromptFile,
    [string]$OutFile,
    [int]$TimeoutSec = 180
)

$Model = 'gemini-4-neon-high'   # The only model this project uses. No fallback.
$utf8 = New-Object System.Text.UTF8Encoding($false)
try { [Console]::OutputEncoding = $utf8 } catch {}

function Stop-WithError([int]$Code, [string]$Message) {
    [Console]::Error.WriteLine("ask-agy ERROR: $Message")
    exit $Code
}

# Quote one argument by the Windows C runtime rules (PowerShell 5.1 does not escape inner quotes).
function ConvertTo-NativeArg([string]$Value) {
    $s = [regex]::Replace($Value, '(\\*)"', '$1$1\"')
    $s = [regex]::Replace($s, '(\\+)$', '$1$1')
    return '"' + $s + '"'
}

if ([bool]$Prompt -eq [bool]$PromptFile) { Stop-WithError 2 'Give either -Prompt or -PromptFile.' }
if ($TimeoutSec -lt 1) { Stop-WithError 2 '-TimeoutSec must be at least 1.' }
if ($PromptFile) {
    if (-not (Test-Path -LiteralPath $PromptFile -PathType Leaf)) { Stop-WithError 2 "Prompt file not found: $PromptFile" }
    $Prompt = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $PromptFile).ProviderPath, $utf8)
}
if (-not $Prompt.Trim()) { Stop-WithError 2 'The prompt is empty.' }

$exe = "$env:LOCALAPPDATA\agy\bin\agy.exe"
if (-not (Test-Path -LiteralPath $exe)) {
    $cmd = Get-Command agy.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $cmd) { Stop-WithError 1 'agy.exe was not found. Install it from antigravity.google.' }
    $exe = $cmd.Source
}

# --no-server keeps everything in one process tree, so a timeout can stop all of it.
$arguments = "--no-server --model $Model " + (ConvertTo-NativeArg "--print=$Prompt")
if ($arguments.Length -gt 32000) { Stop-WithError 2 'The prompt is too long for a Windows command line (about 32000 characters). Split it.' }

# Run in an empty folder so that agy does not see the project files (real IPs and MACs).
$work = Join-Path ([IO.Path]::GetTempPath()) ('ask-agy-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $work)

try {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $exe
    $psi.Arguments = $arguments
    $psi.WorkingDirectory = $work
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = $utf8
    $psi.StandardErrorEncoding = $utf8

    $p = [Diagnostics.Process]::Start($psi)
    $p.StandardInput.Close()
    $outTask = $p.StandardOutput.ReadToEndAsync()
    $errTask = $p.StandardError.ReadToEndAsync()

    if (-not $p.WaitForExit($TimeoutSec * 1000)) {
        & "$env:SystemRoot\System32\taskkill.exe" /PID $p.Id /T /F | Out-Null
        Stop-WithError 3 "No answer within $TimeoutSec seconds. agy was stopped."
    }
    [void][Threading.Tasks.Task]::WaitAll(@($outTask, $errTask), 5000)
    $out = if ($outTask.IsCompleted) { $outTask.Result.Trim() } else { '' }
    $err = if ($errTask.IsCompleted) { $errTask.Result.Trim() } else { '' }

    if ($p.ExitCode -ne 0 -or -not $out) {
        $all = "$err`n$out".Trim()
        if ($all -match '(?i)quota|RESOURCE_EXHAUSTED|rate limit|\b429\b') {
            Stop-WithError 6 "Gemini Neon quota is exhausted. Run 'agy usage' to check it. Details: $all"
        }
        if ($all -match '(?i)sign(ed)?[ -]?in|log(ged)?[ -]?in|UNAUTHENTICATED|not authenticated|\b401\b') {
            Stop-WithError 5 "Sign-in needed. The user must run 'agy' and sign in. Details: $all"
        }
        if ($p.ExitCode -ne 0) { Stop-WithError 1 "agy exited with code $($p.ExitCode). Details: $all" }
        Stop-WithError 4 "agy returned empty output. Details: $all"
    }

    if ($OutFile) {
        # Drop a Markdown fence when it wraps the whole answer.
        $m = [regex]::Match($out, '\A```[^\r\n]*\r?\n(.*?)\r?\n```\z', 'Singleline')
        if ($m.Success) { $out = $m.Groups[1].Value }
        $path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutFile)
        [IO.File]::WriteAllText($path, $out, $utf8)
        Write-Output "Saved: $path"
    } else {
        Write-Output $out
    }
    exit 0
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
