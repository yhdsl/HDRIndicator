#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Converts the HDRIndicator SVG icons to single-frame 256px ICO files.

.DESCRIPTION
    Each SVG is rasterized at 256x256 and packed into a single-frame ICO file.
    The default input and output directory is the repository's icons directory.

.PARAMETER IconsDirectory
    Optional directory containing sdr.svg and hdr.svg. The generated sdr.ico
    and hdr.ico files are written to the same directory.

.NOTES
    Dependencies:
    - PowerShell 7 (the `pwsh` executable), which runs on Windows and Linux.
    - ImageMagick 6/7 (the `magick` executable, or the ImageMagick `convert`
      executable on Linux) is preferred and is sufficient on its own.
    - Inkscape 1.x and icoutils (the `icotool` executable) are optional
      fallbacks when ImageMagick cannot rasterize SVG input.

    The script identifies ImageMagick before accepting a `convert` executable,
    so Windows convert.exe is never mistaken for the ImageMagick command.
#>
[CmdletBinding()]
param(
    [Parameter()]
    [string]$IconsDirectory = (Join-Path -Path $PSScriptRoot -ChildPath 'icons')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$IconNames = @('sdr', 'hdr')
$IconSizes = @(256)
$TemporaryDirectory = $null
$ExitCode = 1

function Resolve-Executable {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name
    )

    $Commands = @(Get-Command -Name $Name -CommandType Application -ErrorAction SilentlyContinue)
    if ($Commands.Count -gt 0) {
        return $Commands[0].Source
    }

    return $null
}

function Resolve-ImageMagick {
    foreach ($Name in @('magick', 'convert')) {
        $Candidate = Resolve-Executable -Name $Name
        if ($null -eq $Candidate) {
            continue
        }

        try {
            $VersionOutput = (& $Candidate '-version' 2>&1 | Out-String)
            $VersionExitCode = $LASTEXITCODE
            if ($VersionExitCode -eq 0 -and $VersionOutput -match 'ImageMagick') {
                return $Candidate
            }
        }
        catch {
            # Try the next candidate when a command cannot be queried.
        }
    }

    return $null
}

function Invoke-External {
    param(
        [Parameter(Mandatory = $true)]
        [string]$FilePath,

        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    & $FilePath @Arguments
    $CommandExitCode = $LASTEXITCODE
    if ($CommandExitCode -ne 0) {
        throw "Command '$FilePath' failed with exit code $CommandExitCode."
    }
}

function Assert-IcoFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,

        [Parameter(Mandatory = $true)]
        [int[]]$ExpectedSizes
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "ICO output was not created: '$Path'."
    }

    $Bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($Bytes.Length -lt 6) {
        throw "ICO output is too small to contain an icon directory: '$Path'."
    }

    $Reserved = [System.BitConverter]::ToUInt16($Bytes, 0)
    $Type = [System.BitConverter]::ToUInt16($Bytes, 2)
    $ImageCount = [System.BitConverter]::ToUInt16($Bytes, 4)
    $DirectoryLength = 6 + (16 * $ImageCount)

    if ($Reserved -ne 0 -or $Type -ne 1 -or $ImageCount -eq 0) {
        throw "ICO output has an invalid icon directory: '$Path'."
    }
    if ($Bytes.Length -lt $DirectoryLength) {
        throw "ICO output has a truncated icon directory: '$Path'."
    }

    $Dimensions = @()
    for ($Index = 0; $Index -lt $ImageCount; $Index++) {
        $EntryOffset = 6 + (16 * $Index)
        $Width = [int]$Bytes[$EntryOffset]
        $Height = [int]$Bytes[$EntryOffset + 1]
        if ($Width -eq 0) {
            $Width = 256
        }
        if ($Height -eq 0) {
            $Height = 256
        }

        $ImageLength = [System.BitConverter]::ToUInt32($Bytes, $EntryOffset + 8)
        $ImageOffset = [System.BitConverter]::ToUInt32($Bytes, $EntryOffset + 12)
        $ImageEnd = [uint64]$ImageOffset + [uint64]$ImageLength
        if ($ImageLength -eq 0 -or $ImageOffset -lt $DirectoryLength -or $ImageEnd -gt [uint64]$Bytes.Length) {
            throw "ICO output contains an invalid image entry: '$Path'."
        }

        $Dimensions += ('{0}x{1}' -f $Width, $Height)
    }

    foreach ($Size in $ExpectedSizes) {
        $ExpectedDimension = '{0}x{0}' -f $Size
        if ($Dimensions -notcontains $ExpectedDimension) {
            throw "ICO output '$Path' is missing the $ExpectedDimension image size."
        }
    }

    if ($Dimensions.Count -ne $ExpectedSizes.Count) {
        throw "ICO output '$Path' contains an unexpected number of image sizes."
    }
}

try {
    if (-not (Test-Path -LiteralPath $IconsDirectory -PathType Container)) {
        throw "Icon directory does not exist: '$IconsDirectory'."
    }

    $Inkscape = Resolve-Executable -Name 'inkscape'
    $Magick = Resolve-ImageMagick
    $IcoTool = Resolve-Executable -Name 'icotool'
    if ($null -eq $Magick -and ($null -eq $Inkscape -or $null -eq $IcoTool)) {
        throw "Missing conversion dependencies: ImageMagick ('magick' or ImageMagick 'convert'), or the Inkscape ('inkscape') and icoutils ('icotool') fallback pair."
    }

    $TemporaryDirectory = Join-Path -Path ([System.IO.Path]::GetTempPath()) -ChildPath ('hdrindicator-icons-' + [System.Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $TemporaryDirectory -Force | Out-Null

    foreach ($IconName in $IconNames) {
        $SvgPath = Join-Path -Path $IconsDirectory -ChildPath ($IconName + '.svg')
        $OutputPath = Join-Path -Path $IconsDirectory -ChildPath ($IconName + '.ico')

        if (-not (Test-Path -LiteralPath $SvgPath -PathType Leaf)) {
            throw "Icon input does not exist: '$SvgPath'."
        }

        $TemporaryIcoPath = Join-Path -Path $TemporaryDirectory -ChildPath ($IconName + '.ico')
        $Converted = $false
        $DirectConversionError = $null

        if ($null -ne $Magick) {
            try {
                $MagickArguments = @(
                    '-background',
                    'none',
                    '-density',
                    '1536',
                    $SvgPath,
                    '-resize',
                    '256x256',
                    '-alpha',
                    'on',
                    $TemporaryIcoPath
                )
                Invoke-External -FilePath $Magick -Arguments $MagickArguments
                Assert-IcoFile -Path $TemporaryIcoPath -ExpectedSizes $IconSizes
                $Converted = $true
            }
            catch {
                $DirectConversionError = $_.Exception.Message
                Remove-Item -LiteralPath $TemporaryIcoPath -Force -ErrorAction SilentlyContinue
            }
        }

        if (-not $Converted) {
            if ($null -eq $Inkscape) {
                throw "ImageMagick could not convert '$SvgPath', and Inkscape is unavailable for fallback conversion. Details: $DirectConversionError"
            }

            $PngPaths = @()
            foreach ($Size in $IconSizes) {
                $PngPath = Join-Path -Path $TemporaryDirectory -ChildPath ('{0}-{1}.png' -f $IconName, $Size)
                $InkscapeArguments = @(
                    $SvgPath,
                    ('--export-filename=' + $PngPath),
                    ('--export-width=' + $Size),
                    ('--export-height=' + $Size),
                    '--export-area-page',
                    '--export-background-opacity=0'
                )
                Invoke-External -FilePath $Inkscape -Arguments $InkscapeArguments

                if (-not (Test-Path -LiteralPath $PngPath -PathType Leaf)) {
                    throw "Inkscape did not create the expected PNG: '$PngPath'."
                }
                if ((Get-Item -LiteralPath $PngPath).Length -eq 0) {
                    throw "Inkscape created an empty PNG: '$PngPath'."
                }

                $PngPaths += $PngPath
            }

            if ($null -ne $Magick) {
                $MagickArguments = @('-background', 'none')
                $MagickArguments += $PngPaths
                $MagickArguments += @('-alpha', 'on', $TemporaryIcoPath)
                Invoke-External -FilePath $Magick -Arguments $MagickArguments
            }
            else {
                $IcoToolArguments = @('--create', ('--output=' + $TemporaryIcoPath))
                $IcoToolArguments += $PngPaths
                Invoke-External -FilePath $IcoTool -Arguments $IcoToolArguments
            }

            Assert-IcoFile -Path $TemporaryIcoPath -ExpectedSizes $IconSizes
        }

        Move-Item -LiteralPath $TemporaryIcoPath -Destination $OutputPath -Force
        Write-Host ("Generated {0} ({1}x{1}, {2})" -f $OutputPath, $IconSizes[0], ($IconSizes -join ', '))
    }

    $ExitCode = 0
}
catch {
    [Console]::Error.WriteLine(('Icon conversion failed: ' + $_.Exception.Message))
}
finally {
    if ($null -ne $TemporaryDirectory -and (Test-Path -LiteralPath $TemporaryDirectory)) {
        Remove-Item -LiteralPath $TemporaryDirectory -Recurse -Force -ErrorAction SilentlyContinue
    }
}

exit $ExitCode
