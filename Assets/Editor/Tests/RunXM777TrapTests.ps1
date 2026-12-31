<# Runs persistent XM777 tests and removes their temporary Assets copy in all exit paths. #>
[CmdletBinding()]
param(
    [string]$ProjectPath = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$OutputDirectory = 'C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\tests',
    [ValidateRange(30, 1800)][int]$TimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path
& (Join-Path $PSScriptRoot 'RunEnemyDamageResistanceTests.ps1') -ProjectPath $ProjectPath `
    -OutputDirectory $OutputDirectory -TimeoutSeconds $TimeoutSeconds -Fixtures @('XM777TrapTests')
