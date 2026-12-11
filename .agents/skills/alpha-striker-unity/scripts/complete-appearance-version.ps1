[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[^\\/:*?"<>|\x00-\x1f]+(?<![. ])\z')]
    [string]$ObjectName,

    [Parameter(Mandatory)]
    [ValidateRange(1, 999999)]
    [int]$Version
)

$ErrorActionPreference = 'Stop'

function Get-RegularDirectory([string]$Path) {
    $directory = Get-Item -LiteralPath $Path -Force
    if (-not $directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Expected a directory without redirection: $Path"
    }
    return $directory
}

function Assert-NoReparsePoints([IO.DirectoryInfo]$Directory) {
    foreach ($item in Get-ChildItem -LiteralPath $Directory.FullName -Force) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Cannot remove a version containing a redirected path: $($item.FullName)"
        }
        if ($item.PSIsContainer) {
            Assert-NoReparsePoints $item
        }
    }
}

$assetRoot = Get-RegularDirectory 'C:\Users\ASUS\Desktop\陷阱素材文件夹'
$objectDirectory = Get-RegularDirectory (Join-Path $assetRoot.FullName $ObjectName)
$versionsDirectory = Get-RegularDirectory (Join-Path $objectDirectory.FullName 'versions')
$versionName = 'v{0:D6}' -f $Version
$workingPath = Join-Path $versionsDirectory.FullName "$versionName.wip"
$completedPath = Join-Path $versionsDirectory.FullName $versionName
$lockPath = Join-Path $versionsDirectory.FullName '.complete.lock'

# Serialize promotion and cleanup for this object. A failed process releases the handle.
$lock = [IO.File]::Open($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
try {
    if (Test-Path -LiteralPath $workingPath) {
        $workingDirectory = Get-RegularDirectory $workingPath
        if (Test-Path -LiteralPath $completedPath) {
            throw "The completed version already exists: $completedPath"
        }
        Rename-Item -LiteralPath $workingDirectory.FullName -NewName $versionName
    }
    $null = Get-RegularDirectory $completedPath

    $completedVersions = @(
        Get-ChildItem -LiteralPath $versionsDirectory.FullName -Directory -Force |
            Where-Object { $_.Name -cmatch '\Av(?!000000)[0-9]{6}\z' } |
            Sort-Object -Property Name -Descending
    )

    foreach ($directory in $completedVersions) {
        if ($directory.Parent.FullName -ne $versionsDirectory.FullName -or
            ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected version directory: $($directory.FullName)"
        }
    }

    $oldVersions = @($completedVersions | Select-Object -Skip 2)
    foreach ($directory in $oldVersions) {
        Assert-NoReparsePoints $directory
        Remove-Item -LiteralPath $directory.FullName -Recurse -Force
    }

    $completedVersions | Select-Object -First 2 -ExpandProperty FullName
}
finally {
    $lock.Dispose()
}
