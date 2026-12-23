$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$destination = Join-Path (Split-Path -Parent $PSScriptRoot) 'YTDownload.exe'
$arguments = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/debug-', '/utf8output',
    '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll', '/reference:System.Web.Extensions.dll',
    ('/win32manifest:' + (Join-Path $PSScriptRoot 'app.manifest')),
    ('/out:' + $destination),
    (Join-Path $PSScriptRoot 'Localization.cs'),
    (Join-Path $PSScriptRoot 'ModernControls.cs'),
    (Join-Path $PSScriptRoot 'PreviewService.cs'),
    (Join-Path $PSScriptRoot 'Engine.cs'),
    (Join-Path $PSScriptRoot 'MainWindow.cs'),
    (Join-Path $PSScriptRoot 'UiRegression.cs'),
    (Join-Path $PSScriptRoot 'AssemblyInfo.cs'))
if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'app.ico')) { $arguments += '/win32icon:' + (Join-Path $PSScriptRoot 'app.ico') }
& $compiler $arguments
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Output $destination
