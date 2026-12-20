# Compila dist\67soundbar.exe con el compilador de C# que ya trae Windows.
$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force "$PSScriptRoot\dist" | Out-Null

# Con cien sprites la linea de comandos seria demasiado larga: van en un archivo de respuesta.
$options = @(
    '/nologo /target:winexe /optimize+ /warnaserror+ /codepage:65001'
    "/out:`"$PSScriptRoot\dist\67soundbar.exe`""
    "/win32manifest:`"$PSScriptRoot\src\app.manifest`""
    "/win32icon:`"$PSScriptRoot\assets\67.ico`""
    "/lib:`"$fx`",`"$fx\WPF`""
    '/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll'
    '/r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll'
    "/resource:`"$PSScriptRoot\assets\67.wav`",67.wav"
    "/resource:`"$PSScriptRoot\assets\67.ico`",67.ico"
    Get-ChildItem "$PSScriptRoot\assets\sprites\*.png" | ForEach-Object { "/resource:`"$($_.FullName)`",$($_.Name)" }
    "`"$PSScriptRoot\src\*.cs`""
)
$response = [IO.Path]::GetTempFileName()
try {
    $options | Out-File $response -Encoding utf8
    & "$fx\csc.exe" /noconfig "@$response"
    if ($LASTEXITCODE -ne 0) { throw 'La compilacion ha fallado (si la app esta abierta, cierrala antes).' }
} finally { Remove-Item $response }
Write-Host "OK: $PSScriptRoot\dist\67soundbar.exe"
