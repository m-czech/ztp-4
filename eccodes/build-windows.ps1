<#
.SYNOPSIS
    Kompilacja ecCodes (biblioteka C + narzędzia CLI) ze źródeł na Windows: MSVC + CMake + Ninja.

.DESCRIPTION
    Odpowiednik eccodes/build-linux.sh. Najpierw budowana jest libaec (kompresja CCSDS używana
    w GRIB2 ECMWF – ecCodes >= 2.42 wymaga libaec >= 1.1.4), następnie ecCodes.

    Wymagania:
      * Visual Studio 2022/2026 lub Build Tools z obciążeniem "Programowanie aplikacji klasycznych w C++"
        (Microsoft.VisualStudio.Workload.VCTools z komponentami zalecanymi – zawiera CMake i Ninja), np.:
          winget install Microsoft.VisualStudio.2022.BuildTools --override "--quiet --wait --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"
      * tar.exe (wbudowany w Windows 10 1803+)

    Wynik w katalogu -Prefix:
      bin\eccodes.dll, bin\aec.dll, bin\grib_ls.exe, bin\codes_info.exe, ...
      share\eccodes\definitions, share\eccodes\samples

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File eccodes\build-windows.ps1 -Prefix C:\eccodes
#>
[CmdletBinding()]
param(
    [string]$EccodesVersion = "2.50.0",
    [string]$LibaecVersion = "1.1.4",
    [string]$Prefix = "C:\eccodes",
    [string]$WorkDir = (Join-Path $env:TEMP "eccodes-build")
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

function Initialize-Msvc {
    if (Get-Command cl.exe -ErrorAction SilentlyContinue) { return }

    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $vs = if (Test-Path $vswhere) {
        & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    }
    if (-not $vs) {
        throw "Nie znaleziono kompilatora MSVC. Zainstaluj obciążenie 'Programowanie aplikacji klasycznych w C++' (VCTools)."
    }

    Import-Module (Join-Path $vs "Common7\Tools\Microsoft.VisualStudio.DevShell.dll")
    Enter-VsDevShell -VsInstallPath $vs -SkipAutomaticLocation -DevCmdArguments "-arch=x64 -host_arch=x64" | Out-Null
}

function Get-Source([string]$Url, [string]$Name) {
    $dir = Join-Path $WorkDir $Name
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
    New-Item -ItemType Directory -Force $dir | Out-Null

    $archive = "$dir.tar.gz"
    Write-Host ">> Pobieranie $Url"
    Invoke-WebRequest -Uri $Url -OutFile $archive -UseBasicParsing
    tar -xzf $archive -C $dir --strip-components=1
    if ($LASTEXITCODE) { throw "Nie udało się rozpakować $archive" }
    return $dir
}

function Invoke-CMakeBuild([string]$Source, [string[]]$Options) {
    $build = Join-Path $Source "_build"
    cmake -S $Source -B $build -G Ninja `
        -DCMAKE_BUILD_TYPE=Release `
        "-DCMAKE_INSTALL_PREFIX=$Prefix" `
        "-DCMAKE_PREFIX_PATH=$Prefix" `
        @Options
    if ($LASTEXITCODE) { throw "CMake: konfiguracja $Source nie powiodła się" }

    cmake --build $build --parallel
    if ($LASTEXITCODE) { throw "CMake: kompilacja $Source nie powiodła się" }

    cmake --install $build
    if ($LASTEXITCODE) { throw "CMake: instalacja $Source nie powiodła się" }
}

Initialize-Msvc
New-Item -ItemType Directory -Force $WorkDir | Out-Null

Write-Host ">> libaec $LibaecVersion"
$libaec = Get-Source "https://github.com/MathisRosenhauer/libaec/releases/download/v$LibaecVersion/libaec-$LibaecVersion.tar.gz" "libaec"
Invoke-CMakeBuild $libaec @("-DBUILD_TESTING=OFF")

Write-Host ">> ecCodes $EccodesVersion"
$eccodes = Get-Source "https://confluence.ecmwf.int/download/attachments/45757960/eccodes-$EccodesVersion-Source.tar.gz" "eccodes"
Invoke-CMakeBuild $eccodes @(
    "-DENABLE_FORTRAN=OFF",
    "-DENABLE_NETCDF=OFF",
    "-DENABLE_EXAMPLES=OFF",
    "-DENABLE_TESTS=OFF",
    "-DENABLE_AEC=ON",
    "-DENABLE_JPG=OFF",
    "-DENABLE_PNG=OFF",
    "-DENABLE_MEMFS=OFF",
    "-DIEEE_LE=1"
)

& (Join-Path $Prefix "bin\codes_info.exe")
Write-Host ""
Write-Host "Gotowe. Uruchomienie API z tą biblioteką:"
Write-Host "  `$env:Weather__EccodesLibraryPath = '$Prefix\bin\eccodes.dll'"
Write-Host "  dotnet run --project src\Weather.Api"
