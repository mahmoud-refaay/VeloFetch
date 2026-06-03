param(
    [string]$Version = "0.1.0",
    [string]$Runtime = "win-x64",
    [string]$CertificateThumbprint = "",
    [string]$PfxPath = "",
    [securestring]$PfxPassword,
    [string]$TimestampServer = "http://timestamp.digicert.com",
    [switch]$SkipSigning
)

$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$project = Join-Path $root "src\VeloFetch.UI\VeloFetch.UI.csproj"
$issScript = Join-Path $root "installer\windows\VeloFetch.iss"
$publishDir = Join-Path $root "artifacts\publish\VeloFetch"
$installerDir = Join-Path $root "artifacts\installer"
$iconFile = Join-Path $root "src\VeloFetch.UI\Assets\velofetch.ico"
$signScript = Join-Path $root "scripts\Sign-Release.ps1"

function Assert-InWorkspace {
    param([string]$Path)

    $fullPath = [System.IO.Path]::GetFullPath($Path)
    if (-not $fullPath.StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean path outside workspace: $fullPath"
    }
}

function Find-InnoCompiler {
    $pathCandidate = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
    if ($pathCandidate) {
        return $pathCandidate.Source
    }

    $knownPaths = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
    )

    foreach ($candidate in $knownPaths) {
        if (Test-Path $candidate) {
            return $candidate
        }
    }

    throw "Inno Setup 6 compiler was not found. Install Inno Setup 6 or add ISCC.exe to PATH."
}

function Invoke-OptionalSigning {
    param([string[]]$Files)

    if ($SkipSigning) {
        return
    }

    if ([string]::IsNullOrWhiteSpace($CertificateThumbprint) -and [string]::IsNullOrWhiteSpace($PfxPath)) {
        Write-Host "Signing skipped: no code signing certificate was provided."
        return
    }

    $signParams = @{
        Files = $Files
        TimestampServer = $TimestampServer
    }

    if (-not [string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
        $signParams.CertificateThumbprint = $CertificateThumbprint
    }

    if (-not [string]::IsNullOrWhiteSpace($PfxPath)) {
        $signParams.PfxPath = $PfxPath
        if ($PfxPassword) {
            $signParams.PfxPassword = $PfxPassword
        }
    }

    & $signScript @signParams
}

Assert-InWorkspace $publishDir
Assert-InWorkspace $installerDir

if (Test-Path $publishDir) {
    Remove-Item -LiteralPath $publishDir -Recurse -Force
}

if (Test-Path $installerDir) {
    Remove-Item -LiteralPath $installerDir -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $publishDir, $installerDir | Out-Null

$fileVersion = if ($Version.Split(".").Length -eq 3) { "$Version.0" } else { $Version }

dotnet publish $project `
    -c Release `
    -r $Runtime `
    --self-contained true `
    -p:PublishProfile=win-x64-self-contained `
    -p:Version=$Version `
    -p:FileVersion=$fileVersion `
    -p:PublishDir="$publishDir\"

$exePath = Join-Path $publishDir "VeloFetch.exe"
if (-not (Test-Path $exePath)) {
    throw "Publish completed, but VeloFetch.exe was not found at $exePath"
}

Invoke-OptionalSigning -Files @($exePath)

$inno = Find-InnoCompiler

& $inno `
    "/DAppVersion=$Version" `
    "/DAppFileVersion=$fileVersion" `
    "/DPublishDir=$publishDir" `
    "/DOutputDir=$installerDir" `
    "/DIconFile=$iconFile" `
    $issScript

$setupPath = Join-Path $installerDir "VeloFetchSetup-$Version.exe"
if (-not (Test-Path $setupPath)) {
    throw "Installer build completed, but setup file was not found at $setupPath"
}

Invoke-OptionalSigning -Files @($setupPath)

Write-Host "Installer created: $setupPath"
