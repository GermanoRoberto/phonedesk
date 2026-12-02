# Automated security tests for install.ps1: strict SHA-256 abort and safe uninstall path guards.
$ErrorActionPreference = 'Continue'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$script = Join-Path $repo 'install.ps1'
$tmp = Join-Path $env:TEMP ('nuvra-ps1-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null

try {
    $sample = Join-Path $tmp 'NuvraDockAgent-1.0.7-win-x64.zip'
    [System.IO.File]::WriteAllText($sample, 'sample payload')
    $goodHash = (Get-FileHash $sample -Algorithm SHA256).Hash.ToLowerInvariant()
    $badHash = ('0' * 64)

    $sumsGood = Join-Path $tmp 'sums_good.txt'
    $sumsBad = Join-Path $tmp 'sums_bad.txt'
    $sumsEmpty = Join-Path $tmp 'sums_empty.txt'
    $sumsMissing = Join-Path $tmp 'sums_nonexistent.txt'
    [System.IO.File]::WriteAllText($sumsGood, "$goodHash  NuvraDockAgent-1.0.7-win-x64.zip`n")
    [System.IO.File]::WriteAllText($sumsBad, "$badHash  NuvraDockAgent-1.0.7-win-x64.zip`n")
    [System.IO.File]::WriteAllText($sumsEmpty, "$goodHash  other-file.zip`n")

    $pwsh = if (Get-Command pwsh -ErrorAction SilentlyContinue) { 'pwsh' } else { 'powershell' }
    & $pwsh -ExecutionPolicy Bypass -File $script -VerifyFile $sample -VerifySums $sumsGood -VerifyAssetName 'NuvraDockAgent-1.0.7-win-x64.zip' | Out-Null; $ecGood = $LASTEXITCODE
    & $pwsh -ExecutionPolicy Bypass -File $script -VerifyFile $sample -VerifySums $sumsBad -VerifyAssetName 'NuvraDockAgent-1.0.7-win-x64.zip' 2>&1 | Out-Null; $ecBad = $LASTEXITCODE
    & $pwsh -ExecutionPolicy Bypass -File $script -VerifyFile $sample -VerifySums $sumsEmpty -VerifyAssetName 'NuvraDockAgent-1.0.7-win-x64.zip' 2>&1 | Out-Null; $ecEmpty = $LASTEXITCODE
    & $pwsh -ExecutionPolicy Bypass -File $script -VerifyFile $sample -VerifySums $sumsMissing -VerifyAssetName 'NuvraDockAgent-1.0.7-win-x64.zip' 2>&1 | Out-Null; $ecMissing = $LASTEXITCODE

    & $pwsh -ExecutionPolicy Bypass -File $script -TestSafeRemovePath "$env:LOCALAPPDATA\NuvraDock\app" | Out-Null; $pOk = $LASTEXITCODE
    & $pwsh -ExecutionPolicy Bypass -File $script -TestSafeRemovePath "" 2>&1 | Out-Null; $pEmpty = $LASTEXITCODE
    & $pwsh -ExecutionPolicy Bypass -File $script -TestSafeRemovePath "C:\" 2>&1 | Out-Null; $pRoot = $LASTEXITCODE
    & $pwsh -ExecutionPolicy Bypass -File $script -TestSafeRemovePath "$env:USERPROFILE" 2>&1 | Out-Null; $pHome = $LASTEXITCODE
    & $pwsh -ExecutionPolicy Bypass -File $script -TestSafeRemovePath "$env:LOCALAPPDATA\OtherApp" 2>&1 | Out-Null; $pOther = $LASTEXITCODE

    Write-Output "install.ps1 sha256  | valid=$ecGood mismatch=$ecBad missing_entry=$ecEmpty missing_file=$ecMissing"
    Write-Output "install.ps1 safe_rm | ok=$pOk empty=$pEmpty root=$pRoot home=$pHome other=$pOther"

    if ($ecGood -ne 0 -or $ecBad -eq 0 -or $ecEmpty -eq 0 -or $ecMissing -eq 0 -or $pOk -ne 0 -or $pEmpty -eq 0 -or $pRoot -eq 0 -or $pHome -eq 0 -or $pOther -eq 0) {
        Write-Error "install.ps1 security tests failed"
        exit 1
    }
    Write-Output "ALL_INSTALL_PS1_SECURITY_TESTS_PASSED"
    exit 0
} finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
