<#
EditMode acceptance for docs/design/ENEMY_DAMAGE_RESISTANCE_PROPOSAL.md steps 1-3:
the damage-category contract, the single categorized settlement entry on EnemyHealth,
and the existing damage sources (weapons, traps, burn) that feed it.
No -quit: the Unity Test Runner must finish asynchronously and write NUnit XML before exiting.
UNITY_INCLUDE_TESTS is command-line-only; no persistent scripting defines or package settings change.
This file MUST stay UTF-8 **with BOM**: Windows PowerShell 5.1 decodes a BOM-less script as the
ANSI code page, which silently corrupts the Chinese default output path below.
#>
[CmdletBinding()]
param(
    [string]$ProjectPath = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$OutputDirectory,
    [ValidateRange(30, 1800)][int]$TimeoutSeconds = 600,
    [string[]]$Fixtures = @(
        'EnemyDamageSettlementTests',
        'EnemyDamageResistanceDataTests',
        'TrapDamageClassificationTests',
        'WeaponDamageProfileTests',
        'WeaponDamageCategoryTests',
        'FireStatusEffectTests'
    )
)

$ErrorActionPreference = 'Stop'
$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path
$versionFile = Join-Path $ProjectPath 'ProjectSettings\ProjectVersion.txt'
$version = (Select-String -LiteralPath $versionFile -Pattern '^m_EditorVersion:\s*(\S+)').Matches[0].Groups[1].Value
$candidates = @(
    "C:\Program Files\Unity $version\Editor\Unity.exe",
    "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe",
    "C:\Program Files\Unity\Hub\Editor\Unity $version\Editor\Unity.exe"
)
$unity = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$unity) { throw "The installed Unity editor must match ProjectVersion.txt ($version)." }
if (Get-Process Unity -ErrorAction SilentlyContinue) {
    throw 'Close the running Unity editor first; this runner never terminates an existing editor.'
}
if (!$OutputDirectory) {
    $OutputDirectory = Join-Path ([Environment]::GetFolderPath('Desktop')) '陷阱素材文件夹\EnemyDamageResistance\step2-unity'
}
$session = Join-Path $OutputDirectory (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
New-Item -ItemType Directory -Path $session -Force | Out-Null
$session = (Resolve-Path -LiteralPath $session).Path
$logPath = Join-Path $session 'editmode.log'
$xmlPath = Join-Path $session 'editmode-results.xml'
$filter = $Fixtures -join '|'
$arguments = '-batchmode -nographics -projectPath "{0}" -runTests -testPlatform EditMode -testFilter "{1}" -extraScriptingDefines=UNITY_INCLUDE_TESTS -testResults "{2}" -logFile "{3}"' -f $ProjectPath, $filter, $xmlPath, $logPath
Write-Host "[damage-resistance] Unity $version; NUnit output: $xmlPath"
$stagedFixtures = @()
try {
    foreach ($fixture in $Fixtures) {
        $source = Join-Path $ProjectPath "Tests~\Editor\$fixture.cs"
        if (!(Test-Path -LiteralPath $source)) { continue }
        $target = Join-Path $ProjectPath "Assets\Editor\$fixture.cs"
        if ((Test-Path -LiteralPath $target) -or (Test-Path -LiteralPath "$target.meta")) {
            throw "Temporary fixture path already occupied: $target"
        }
        Copy-Item -LiteralPath $source -Destination $target
        $stagedFixtures += $target
    }
    $process = Start-Process -FilePath $unity -ArgumentList $arguments -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput (Join-Path $session 'stdout.txt') -RedirectStandardError (Join-Path $session 'stderr.txt')
    # Cache the native handle before waiting: Windows PowerShell can otherwise return a null ExitCode.
    $null = $process.Handle
    if (!$process.WaitForExit($TimeoutSeconds * 1000)) {
        Stop-Process -Id $process.Id -ErrorAction SilentlyContinue
        throw "Damage-resistance tests timed out after $TimeoutSeconds seconds. See $logPath"
    }
    $process.Refresh()
}
finally {
    foreach ($target in $stagedFixtures) {
        Remove-Item -LiteralPath $target
        if (Test-Path -LiteralPath "$target.meta") { Remove-Item -LiteralPath "$target.meta" }
    }
}
if (!(Test-Path -LiteralPath $xmlPath)) {
    throw "Unity exit code $($process.ExitCode) produced no NUnit XML; this is NOT a passing run. See $logPath"
}
[xml]$results = Get-Content -Raw -Encoding UTF8 -LiteralPath $xmlPath
$run = $results.'test-run'
$cases = @($results.SelectNodes('//test-case'))
$fixtureResults = @($results.SelectNodes('//test-suite[@type="TestFixture"]'))
$summary = [ordered]@{
    unityVersion = $version
    exitCode = $process.ExitCode
    result = $run.result
    total = [int]$run.total
    passed = [int]$run.passed
    failed = [int]$run.failed
    skipped = [int]$run.skipped
    xml = $xmlPath
    log = $logPath
    fixtures = @($fixtureResults | ForEach-Object {
        [ordered]@{ name = $_.name; total = [int]$_.total; passed = [int]$_.passed; failed = [int]$_.failed }
    })
}
$summary | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $session 'summary.json')
foreach ($fixture in $Fixtures) {
    $found = @($fixtureResults | Where-Object { $_.name -eq $fixture })
    if ($found.Count -ne 1 -or [int]$found[0].total -le 0) {
        throw "Expected fixture was not executed: $fixture. See $xmlPath"
    }
}
if ($cases.Count -ne [int]$run.total -or $cases.Count -eq 0 -or
    $run.result -ne 'Passed' -or [int]$run.failed -ne 0 -or [int]$run.skipped -ne 0 -or
    @($cases | Where-Object { $_.result -ne 'Passed' }).Count -ne 0 -or
    (Select-String -LiteralPath $logPath -Pattern 'error CS\d+|Scripts have compiler errors')) {
    $cases | Where-Object { $_.result -ne 'Passed' } | ForEach-Object {
        Write-Host ("FAIL: {0}: {1}" -f $_.fullname, $_.failure.message.InnerText)
    }
    throw "Damage-resistance acceptance failed; inspect $xmlPath and $logPath"
}
$summary.fixtures | ForEach-Object { Write-Host ("[damage-resistance] {0}: {1}/{2} passed" -f $_.name, $_.passed, $_.total) }
Write-Host "ENEMY_DAMAGE_RESISTANCE_NUNIT_PASS: $($run.passed)/$($run.total); $xmlPath"

