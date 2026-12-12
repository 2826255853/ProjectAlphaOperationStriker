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

$assetRoot = Get-RegularDirectory 'C:\Users\ASUS\Desktop\陷阱素材文件夹'
$objectDirectory = Get-RegularDirectory (Join-Path $assetRoot.FullName $ObjectName)
$versionsDirectory = Get-RegularDirectory (Join-Path $objectDirectory.FullName 'versions')
$versionName = 'v{0:D6}' -f $Version
$workingPath = Join-Path $versionsDirectory.FullName "$versionName.wip"
$completedPath = Join-Path $versionsDirectory.FullName $versionName
$lockPath = Join-Path $versionsDirectory.FullName '.complete.lock'

# Serialize promotion for this object. A failed process releases the handle.
$lock = [IO.File]::Open($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
try {
    if (Test-Path -LiteralPath $workingPath) {
        $workingDirectory = Get-RegularDirectory $workingPath
        if (Test-Path -LiteralPath $completedPath) {
            throw "The completed version already exists: $completedPath"
        }
        Rename-Item -LiteralPath $workingDirectory.FullName -NewName $versionName
    }
    (Get-RegularDirectory $completedPath).FullName
}
finally {
    $lock.Dispose()
}
