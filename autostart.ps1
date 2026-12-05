param([switch]$Disable)

$ErrorActionPreference = 'Stop'
$viewer = Join-Path $PSScriptRoot 'CodexTokenViewer.exe'
$startup = [Environment]::GetFolderPath([Environment+SpecialFolder]::Startup)
if ([string]::IsNullOrEmpty($startup)) { throw 'Windows did not return a Startup folder for the current user.' }
$linkPath = Join-Path $startup 'Codex Token Viewer.lnk'
$shell = New-Object -ComObject WScript.Shell
if (Test-Path -LiteralPath $linkPath) {
    $existing = $shell.CreateShortcut($linkPath)
    if ($existing.TargetPath -ne $viewer) { throw 'The existing startup shortcut belongs to a different installation.' }
    if ($Disable) {
        Remove-Item -LiteralPath $linkPath
        Write-Output 'Codex Token Viewer startup disabled.'
        return
    }
}
if ($Disable) { Write-Output 'Codex Token Viewer has no startup shortcut.'; return }
if (-not (Test-Path -LiteralPath $viewer -PathType Leaf)) { throw 'Build CodexTokenViewer.exe before enabling startup.' }
if (-not (Test-Path -LiteralPath $startup -PathType Container)) { New-Item -ItemType Directory -Path $startup | Out-Null }
$link = $shell.CreateShortcut($linkPath)
$link.TargetPath = $viewer
$link.WorkingDirectory = $PSScriptRoot
$link.Description = 'Show the Codex Token Viewer bar when Codex is in the foreground'
$link.Save()
$saved = $shell.CreateShortcut($linkPath)
if ($saved.TargetPath -ne $viewer -or $saved.WorkingDirectory -ne $PSScriptRoot) { throw 'Could not verify the Startup shortcut.' }
Write-Output $linkPath
