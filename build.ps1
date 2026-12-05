$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'The .NET Framework 4.8 x64 compiler is required.' }

$src = Join-Path $PSScriptRoot 'src'
$exe = Join-Path $PSScriptRoot 'CodexTokenViewer.exe'
$wpf = Join-Path $framework 'WPF'
$references = @(
    (Join-Path $framework 'Microsoft.CSharp.dll'),
    (Join-Path $framework 'System.Drawing.dll'),
    (Join-Path $framework 'System.Windows.Forms.dll'),
    (Join-Path $framework 'System.Web.Extensions.dll'),
    (Join-Path $framework 'System.Xaml.dll'),
    (Join-Path $wpf 'WindowsBase.dll'),
    (Join-Path $wpf 'PresentationCore.dll'),
    (Join-Path $wpf 'PresentationFramework.dll')
) | ForEach-Object { '/reference:' + $_ }
$sources = @(Get-ChildItem -LiteralPath $src -File -Filter '*.cs' | Select-Object -ExpandProperty FullName)
$resource = '/resource:' + (Join-Path $src 'Viewer.xaml') + ',Viewer.xaml'
$icon = Join-Path $PSScriptRoot 'assets\TrayIcon.ico'
$iconResource = '/resource:' + $icon + ',TrayIcon.ico'
$manifest = '/win32manifest:' + (Join-Path $src 'app.manifest')

& $compiler /nologo /utf8output /codepage:65001 /warnaserror+ /optimize+ /platform:x64 /target:winexe ("/out:$exe") $resource $iconResource ("/win32icon:$icon") $manifest @references @sources
if ($LASTEXITCODE -ne 0) { throw "C# compiler exited with code $LASTEXITCODE." }
Write-Output $exe
