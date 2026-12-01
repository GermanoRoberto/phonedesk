#Requires -Version 5.1
<#
.SYNOPSIS
  Instalador oficial do Nuvra Dock para Windows (x64).
  Uso: irm https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.ps1 | iex
#>
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$Repo = 'GermanoRoberto/phonedesk'
$LocalDir = Join-Path $env:LOCALAPPDATA 'NuvraDock'
$InstallDir = Join-Path $LocalDir 'app'
$PtDir = Join-Path $LocalDir 'platform-tools'
$TmpDir = Join-Path $env:TEMP ('nuvradock-install-' + [guid]::NewGuid().ToString('N'))

Write-Host ''
Write-Host '=== Instalador Nuvra Dock (Windows) ===' -ForegroundColor Cyan

# 1. Descobrir última tag via redirect web (sem cota de REST API)
$latestUrl = "https://github.com/$Repo/releases/latest"
$req = [System.Net.HttpWebRequest]::Create($latestUrl)
$req.AllowAutoRedirect = $false
$req.UserAgent = 'NuvraDock-Installer/1.0'
$res = $req.GetResponse()
$loc = $res.Headers['Location']
$res.Close()

if (-not $loc -or ($loc -notmatch '/releases/tag/([^/]+)$')) {
    throw "Nao foi possivel localizar a ultima release em $latestUrl"
}
$Tag = $Matches[1]
$Version = $Tag.TrimStart('v', 'V')
Write-Host "Versao encontrada: $Tag" -ForegroundColor Green

New-Item -ItemType Directory -Force -Path $TmpDir | Out-Null
try {
    $zipName = "NuvraDockAgent-$Version-win-x64.zip"
    $sumsName = "SHA256SUMS-$Version.txt"
    $dlBase = "https://github.com/$Repo/releases/download/$Tag"
    $zipPath = Join-Path $TmpDir $zipName
    $sumsPath = Join-Path $TmpDir $sumsName

    Write-Host "Baixando $zipName..."
    Invoke-WebRequest -Uri "$dlBase/$zipName" -OutFile $zipPath -UseBasicParsing
    try {
        Invoke-WebRequest -Uri "$dlBase/$sumsName" -OutFile $sumsPath -UseBasicParsing
        $expectedLine = Get-Content $sumsPath | Where-Object { $_ -match ([regex]::Escape($zipName) + '$') } | Select-Object -First 1
        if ($expectedLine) {
            $expectedHash = ($expectedLine.Trim() -split '\s+')[0].ToLowerInvariant()
            $actualHash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($actualHash -ne $expectedHash) {
                throw "Checksum SHA-256 divergente para $zipName (esperado $expectedHash, obtido $actualHash)"
            }
            Write-Host 'Integridade SHA-256 verificada.' -ForegroundColor Green
        }
    } catch {
        Write-Warning "Aviso na verificacao de checksum: $($_.Exception.Message)"
    }

    # 2. Encerrar instancias em execucao
    Get-Process -Name 'NuvraDockAgent','PhoneDeskAgent' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 600

    # 3. Extrair para %LOCALAPPDATA%\NuvraDock\app
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    Expand-Archive -Path $zipPath -DestinationPath $InstallDir -Force
    Write-Host "Instalado em: $InstallDir" -ForegroundColor Green

    # 4. Garantir ADB (Android Platform Tools)
    $hasAdb = $null -ne (Get-Command adb.exe -ErrorAction SilentlyContinue) `
        -or (Test-Path (Join-Path $PtDir 'adb.exe')) `
        -or (Test-Path (Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'))
    if (-not $hasAdb) {
        Write-Host 'ADB nao encontrado no PC — baixando Android Platform Tools oficial do Google...' -ForegroundColor Yellow
        $ptZip = Join-Path $TmpDir 'platform-tools.zip'
        $ptStage = Join-Path $TmpDir 'pt'
        Invoke-WebRequest -Uri 'https://dl.google.com/android/repository/platform-tools-latest-windows.zip' -OutFile $ptZip -UseBasicParsing
        Expand-Archive -Path $ptZip -DestinationPath $ptStage -Force
        if (Test-Path $PtDir) { Remove-Item -Recurse -Force $PtDir }
        Move-Item -Path (Join-Path $ptStage 'platform-tools') -Destination $PtDir
        Write-Host "ADB instalado em: $PtDir" -ForegroundColor Green
    }

    # 5. Atalho no Startup do Windows (e remover PhoneDesk legado)
    $exePath = Join-Path $InstallDir 'NuvraDockAgent.exe'
    $startupDir = [Environment]::GetFolderPath('Startup')
    $oldLnk = Join-Path $startupDir 'PhoneDesk.lnk'
    if (Test-Path $oldLnk) { Remove-Item -Force $oldLnk -ErrorAction SilentlyContinue }

    $shell = New-Object -ComObject WScript.Shell
    $lnk = $shell.CreateShortcut((Join-Path $startupDir 'NuvraDock.lnk'))
    $lnk.TargetPath = $exePath
    $lnk.WorkingDirectory = $InstallDir
    $lnk.Description = 'Nuvra Dock Agent'
    $lnk.Save()

    # 6. Iniciar Nuvra Dock Agent
    Write-Host 'Iniciando Nuvra Dock...' -ForegroundColor Cyan
    Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
    Start-Sleep -Seconds 2
    Start-Process 'http://127.0.0.1:8765/'

    Write-Host ''
    Write-Host 'Nuvra Dock instalado e rodando!' -ForegroundColor Green
    Write-Host '  Studio: http://127.0.0.1:8765/'
    Write-Host '  Proximo passo no Android:'
    Write-Host '    1. Ative Depuracao USB nas Opcoes do Desenvolvedor.'
    Write-Host '    2. Conecte o cabo USB e toque em "Permitir depuracao USB" na tela do celular.'
    Write-Host '    3. O Nuvra Dock instala o app automaticamente e configura o Wi-Fi sozinho!'
    Write-Host ''
} finally {
    Remove-Item -Recurse -Force $TmpDir -ErrorAction SilentlyContinue
}
