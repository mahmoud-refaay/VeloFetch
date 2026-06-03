param(
    [Parameter(Mandatory = $true)]
    [string[]]$Files,

    [string]$CertificateThumbprint = "",
    [string]$PfxPath = "",
    [securestring]$PfxPassword,
    [string]$TimestampServer = "http://timestamp.digicert.com",
    [string]$Description = "VeloFetch",
    [string]$DescriptionUrl = "https://example.com"
)

$ErrorActionPreference = "Stop"

function Find-SignTool {
    $command = Get-Command "signtool.exe" -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $roots = @(
        "${env:ProgramFiles(x86)}\Windows Kits\10\bin",
        "${env:ProgramFiles}\Windows Kits\10\bin"
    )

    foreach ($root in $roots) {
        if (-not (Test-Path $root)) {
            continue
        }

        $candidate = Get-ChildItem $root -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match "\\x64\\signtool\.exe$" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1

        if ($candidate) {
            return $candidate.FullName
        }
    }

    throw "signtool.exe was not found. Install the Windows SDK or add signtool.exe to PATH."
}

function Convert-SecureStringToPlainText {
    param([securestring]$SecureValue)

    if (-not $SecureValue) {
        return ""
    }

    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SecureValue)
    try {
        return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr)
    }
}

if ([string]::IsNullOrWhiteSpace($CertificateThumbprint) -and [string]::IsNullOrWhiteSpace($PfxPath)) {
    throw "Provide either -CertificateThumbprint for a certificate in the Windows certificate store, or -PfxPath for a PFX file."
}

if (-not [string]::IsNullOrWhiteSpace($CertificateThumbprint) -and -not [string]::IsNullOrWhiteSpace($PfxPath)) {
    throw "Use either -CertificateThumbprint or -PfxPath, not both."
}

if (-not [string]::IsNullOrWhiteSpace($PfxPath)) {
    $PfxPath = [System.IO.Path]::GetFullPath($PfxPath)
    if (-not (Test-Path $PfxPath)) {
        throw "PFX file was not found: $PfxPath"
    }

    if (-not $PfxPassword) {
        $PfxPassword = Read-Host "Enter PFX password" -AsSecureString
    }
}

$signTool = Find-SignTool
$plainPassword = Convert-SecureStringToPlainText $PfxPassword

try {
    foreach ($file in $Files) {
        $filePath = [System.IO.Path]::GetFullPath($file)
        if (-not (Test-Path $filePath)) {
            throw "File to sign was not found: $filePath"
        }

        $args = @(
            "sign",
            "/fd", "SHA256",
            "/tr", $TimestampServer,
            "/td", "SHA256",
            "/d", $Description,
            "/du", $DescriptionUrl
        )

        if (-not [string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
            $args += @("/sha1", $CertificateThumbprint)
        }
        else {
            $args += @("/f", $PfxPath, "/p", $plainPassword)
        }

        $args += $filePath

        & $signTool @args
        if ($LASTEXITCODE -ne 0) {
            throw "signtool sign failed for $filePath"
        }

        & $signTool verify /pa /v $filePath
        if ($LASTEXITCODE -ne 0) {
            throw "signtool verify failed for $filePath"
        }
    }
}
finally {
    $plainPassword = $null
}
