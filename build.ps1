[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The 64-bit .NET Framework 4.x compiler is required.'
}

function Invoke-CCursorCompiler {
    & $compiler /nologo /optimize+ /codepage:65001 /warnaserror+ $args
    if ($LASTEXITCODE -ne 0) { throw "C# compiler exited with code $LASTEXITCODE." }
}

$dist = Join-Path $PSScriptRoot 'dist'
$output = Join-Path $dist 'CCursor.exe'
$work = Join-Path $dist ('.build-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($work)
Push-Location -LiteralPath $work
try {
    $src = '..\..\src'
    $core = @("$src\Lang.cs", "$src\Cursors.cs", "$src\Scheme.cs")
    $ui = @("$src\App.cs", "$src\Controls.cs", "$src\Appearance.cs", "$src\Tray.cs", "$src\Menu.cs")

    # Generate the original icon locally. The build never reads the user's cursors.
    Invoke-CCursorCompiler /platform:x64 /target:exe /out:Icon.exe /reference:System.Drawing.dll "$src\Icon.cs"
    & '.\Icon.exe' 'CCursor.ico'
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }

    # Keep recovery native x64. Only the resident WinForms app uses the smaller x86 CLR.
    Invoke-CCursorCompiler /platform:x64 /target:winexe /win32icon:CCursor.ico /out:Restore.exe /define:RESTORE @core
    $options = @(
        '/platform:x86', '/target:winexe', '/win32icon:CCursor.ico', '/out:CCursor.exe',
        "/win32manifest:$src\CCursor.manifest",
        '/resource:..\..\LICENSE,CCursor.License', '/resource:Restore.exe,CCursor.Restore',
        '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll'
    )
    Invoke-CCursorCompiler @options @core @ui
    Copy-Item -LiteralPath '.\CCursor.exe' -Destination $output -Force
    Write-Output "Built $output"
} finally {
    Pop-Location
    foreach ($name in @('Icon.exe', 'CCursor.ico', 'Restore.exe', 'CCursor.exe')) {
        [IO.File]::Delete((Join-Path $work $name))
    }
    [IO.Directory]::Delete($work)
}
