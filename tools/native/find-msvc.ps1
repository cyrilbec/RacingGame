# Localise vcvars64.bat via vswhere (Visual Studio 2022 ou Build Tools 2022, charge C++).
# Sortie : chemin de vcvars64.bat sur une ligne. Absent : code 1.
$ErrorActionPreference = 'Stop'

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere)) {
    [Console]::Error.WriteLine('vswhere.exe introuvable. Installer Visual Studio 2022 ou Build Tools 2022 avec la charge « Développement Desktop en C++ ».')
    exit 1
}

$installPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ([string]::IsNullOrWhiteSpace($installPath)) {
    # Repli : instance non enregistrée auprès de vswhere (canal Insiders, VS 2026).
    $candidat = Get-ChildItem -Path (Join-Path $env:ProgramFiles 'Microsoft Visual Studio') -Filter vcvars64.bat -Recurse -Depth 6 -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -like '*\VC\Auxiliary\Build\vcvars64.bat' } | Select-Object -First 1
    if ($null -eq $candidat) {
        [Console]::Error.WriteLine('Installer Visual Studio 2022 ou Build Tools 2022 avec la charge « Développement Desktop en C++ ».')
        exit 1
    }
    $installPath = Split-Path (Split-Path (Split-Path (Split-Path $candidat.FullName)))
}

$vcvars = Join-Path $installPath 'VC\Auxiliary\Build\vcvars64.bat'
if (-not (Test-Path -LiteralPath $vcvars)) {
    [Console]::Error.WriteLine('Installer Visual Studio 2022 ou Build Tools 2022 avec la charge « Développement Desktop en C++ ».')
    exit 1
}

Write-Output $vcvars
exit 0
