param(
    [string]$MSBuild = 'msbuild.exe',
    [string]$ISCC = (Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Inno Setup 6\ISCC.exe')
)
$ErrorActionPreference = 'Stop'
& $MSBuild (Join-Path $PSScriptRoot 'Launcher\Launcher.csproj') /nologo /p:Configuration=Release
if ($LASTEXITCODE -ne 0) { throw 'WinForms compilation failed.' }
$overlay = Join-Path $PSScriptRoot 'Launcher\bin\Release\R49-IEC-Overlay.zip'
if (!(Test-Path -LiteralPath $overlay)) {
    try {
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 120 -Uri 'https://github.com/retrodores/x16-for-all-time/releases/download/v1.0.13/R49-IEC-Overlay.zip' -OutFile $overlay
    } catch {
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 120 -Uri 'https://nightly.link/oodler577/x16-emulator/actions/artifacts/16033677634.zip' -OutFile $overlay
    }
}
if ((Get-FileHash -LiteralPath $overlay -Algorithm SHA256).Hash -ne '5e1b2b22885ad276d28c93cb21f0ffdd36f9b6ee77b22260542744834111ac17') {
    throw 'The IEC overlay archive does not match commit 1bacc27.'
}
& $ISCC (Join-Path $PSScriptRoot 'Installer\Launcher.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
