param([switch]$Disable)

$ErrorActionPreference = 'Stop'
$viewer = Join-Path $PSScriptRoot 'CodexTokenViewer.exe'
$startup = [Environment]::GetFolderPath([Environment+SpecialFolder]::Startup)
if ([string]::IsNullOrEmpty($startup)) { throw 'Windows did not return a Startup folder for the current user.' }
$linkPath = Join-Path $startup 'Codex Token Viewer.lnk'
$shell = New-Object -ComObject WScript.Shell
$description = 'Follow Codex desktop startup and shutdown'
if (Test-Path -LiteralPath $linkPath) {
    $existing = $shell.CreateShortcut($linkPath)
    if ($existing.TargetPath -ne $viewer) {
        $knownShortcut = $existing.Description -in @($description, 'Show the Codex Token Viewer bar when Codex is in the foreground') -and
            [IO.Path]::GetFileName($existing.TargetPath) -eq 'CodexTokenViewer.exe'
        if ($Disable -or -not $knownShortcut) { throw 'The existing startup shortcut belongs to a different installation.' }
    }
}
if ($Disable) {
    $state = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)) 'CodexTokenViewer'
    New-Item -ItemType Directory -Path $state -Force | Out-Null
    $marker = Join-Path $state 'startup-initialized'
    if (-not (Test-Path -LiteralPath $marker)) { [IO.File]::WriteAllText($marker, '') }
    if (Test-Path -LiteralPath $linkPath) { Remove-Item -LiteralPath $linkPath }
    Write-Output 'Codex Token Viewer startup disabled.'
    return
}
if (-not (Test-Path -LiteralPath $viewer -PathType Leaf)) { throw 'Build CodexTokenViewer.exe before enabling startup.' }
if (-not (Test-Path -LiteralPath $startup -PathType Container)) { New-Item -ItemType Directory -Path $startup | Out-Null }
$link = $shell.CreateShortcut($linkPath)
$link.TargetPath = $viewer
$link.WorkingDirectory = $PSScriptRoot
$link.Description = $description
$link.Save()
$saved = $shell.CreateShortcut($linkPath)
if ($saved.TargetPath -ne $viewer -or $saved.WorkingDirectory -ne $PSScriptRoot) { throw 'Could not verify the Startup shortcut.' }
Start-Process -FilePath $viewer -WorkingDirectory $PSScriptRoot -WindowStyle Hidden
Write-Output $linkPath
