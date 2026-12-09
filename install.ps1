# Instalador e desinstalador oficial do Nuvra Dock para Windows (x64).
# Instalar:    irm https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.ps1 | iex
# Desinstalar: .\install.ps1 -Uninstall [-Purge]
$ErrorActionPreference = 'Stop'
& {
    param(
        [switch]$Uninstall,
        [switch]$Purge,
        [string]$VerifyFile,
        [string]$VerifySums,
        [string]$VerifyAssetName,
        [string]$TestSafeRemovePath
    )
    $ErrorActionPreference = 'Stop'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

    $Repo = 'GermanoRoberto/phonedesk'
    if ([string]::IsNullOrWhiteSpace($env:LOCALAPPDATA) -or [string]::IsNullOrWhiteSpace($env:APPDATA)) {
        throw "Variaveis LOCALAPPDATA/APPDATA ausentes. Abortando por seguranca."
    }
    $LocalDir = Join-Path $env:LOCALAPPDATA 'NuvraDock'
    $ConfigDir = Join-Path $env:APPDATA 'NuvraDock'
    $InstallDir = Join-Path $LocalDir 'app'
    $PtDir = Join-Path $LocalDir 'platform-tools'
    # Pinado por SHA-256 calculado em 2026-12-02 a partir de platform-tools_r37.0.3-win.zip (SHA-1 conferido no repository2-3.xml do Google)
    $PtUrl = 'https://dl.google.com/android/repository/platform-tools_r37.0.3-win.zip'
    $PtSha256 = '89d108360a3bf2924d3bea837239edaccc22fd6ff5befd3787c4348a9fe4f09d'

    function Assert-SafeNuvraPath {
        param([string]$TargetPath)
        if ([string]::IsNullOrWhiteSpace($TargetPath)) {
            throw "Caminho vazio recusado na remocao."
        }
        $full = [System.IO.Path]::GetFullPath($TargetPath).TrimEnd('\', '/')
        $allowedExact = @(
            [System.IO.Path]::GetFullPath($InstallDir).TrimEnd('\', '/'),
            [System.IO.Path]::GetFullPath($PtDir).TrimEnd('\', '/'),
            [System.IO.Path]::GetFullPath($LocalDir).TrimEnd('\', '/'),
            [System.IO.Path]::GetFullPath($ConfigDir).TrimEnd('\', '/')
        )
        if ($allowedExact -notcontains $full) {
            throw "Caminho fora das pastas oficiais do Nuvra Dock recusado: $full"
        }
        return $full
    }

    function Remove-SafeNuvraDir {
        param([string]$TargetPath)
        $safe = Assert-SafeNuvraPath -TargetPath $TargetPath
        if (Test-Path $safe) {
            Remove-Item -Recurse -Force -LiteralPath $safe
            Write-Host "Removido: $safe"
        }
    }

    function Assert-Sha256File {
        param(
            [Parameter(Mandatory)][string]$FilePath,
            [Parameter(Mandatory)][string]$ExpectedSha256,
            [Parameter(Mandatory)][string]$Label
        )
        if ([string]::IsNullOrWhiteSpace($ExpectedSha256) -or $ExpectedSha256 -notmatch '^[0-9a-fA-F]{64}$') {
            throw "Checksum SHA-256 ausente ou invalido para $Label."
        }
        $expected = $ExpectedSha256.ToLowerInvariant()
        $actual = (Get-FileHash -Path $FilePath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actual -ne $expected) {
            throw "Checksum SHA-256 divergente para $Label (esperado $expected, obtido $actual). Instalacao abortada."
        }
    }

    function Assert-Sha256FromSums {
        param(
            [Parameter(Mandatory)][string]$FilePath,
            [Parameter(Mandatory)][string]$SumsPath,
            [Parameter(Mandatory)][string]$AssetName
        )
        if (-not (Test-Path $SumsPath)) {
            throw "Arquivo de checksums ausente: $SumsPath. Instalacao abortada."
        }
        $pattern = '^\s*([0-9a-fA-F]{64})\s+\*?' + [regex]::Escape($AssetName) + '\s*$'
        $match = Get-Content $SumsPath | ForEach-Object { if ($_ -match $pattern) { $Matches[1] } } | Select-Object -First 1
        if (-not $match) {
            throw "Entrada SHA-256 nao encontrada para $AssetName em $SumsPath. Instalacao abortada."
        }
        Assert-Sha256File -FilePath $FilePath -ExpectedSha256 $match -Label $AssetName
    }

    # Modo de teste de parse/iex (usado em testes automatizados de "irm | iex")
    if ($env:NUVRA_INSTALL_IEX_CHECK -eq '1') {
        Write-Host 'OK: iex parse & scope verified'
        return
    }

    # Modo de teste de verificacao de hash (usado em testes automatizados)
    if ($VerifyFile -or $VerifySums -or $VerifyAssetName) {
        Assert-Sha256FromSums -FilePath $VerifyFile -SumsPath $VerifySums -AssetName $VerifyAssetName
        Write-Host "OK: SHA-256 verificado para $VerifyAssetName"
        exit 0
    }

    # Modo de teste de seguranca do desinstalador (nao remove nada, apenas valida o path)
    if ($PSBoundParameters.ContainsKey('TestSafeRemovePath')) {
        $validated = Assert-SafeNuvraPath -TargetPath $TestSafeRemovePath
        Write-Host "OK: caminho permitido: $validated"
        exit 0
    }

    # Modo de desinstalacao
    if ($Uninstall) {
        Write-Host ''
        Write-Host '=== Desinstalador Nuvra Dock (Windows) ===' -ForegroundColor Yellow
        Get-Process -Name 'NuvraDockAgent','PhoneDeskAgent' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 600
        $startupDir = [Environment]::GetFolderPath('Startup')
        if (-not [string]::IsNullOrWhiteSpace($startupDir)) {
            foreach ($lnkName in @('NuvraDock.lnk', 'PhoneDesk.lnk')) {
                $lnkPath = Join-Path $startupDir $lnkName
                if (Test-Path -LiteralPath $lnkPath) { Remove-Item -Force -LiteralPath $lnkPath; Write-Host "Removido autostart: $lnkPath" }
            }
        }
        foreach ($dir in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('DesktopDirectory'))) {
            if ([string]::IsNullOrWhiteSpace($dir)) { continue }
            $appLnk = Join-Path $dir 'Nuvra Dock.lnk'
            if (Test-Path -LiteralPath $appLnk) { Remove-Item -Force -LiteralPath $appLnk; Write-Host "Removido atalho: $appLnk" }
        }
        Remove-SafeNuvraDir -TargetPath $InstallDir
        Remove-SafeNuvraDir -TargetPath $PtDir
        if ($Purge) {
            Remove-SafeNuvraDir -TargetPath $LocalDir
            Remove-SafeNuvraDir -TargetPath $ConfigDir
        } else {
            Write-Host "Configuracoes preservadas em: $ConfigDir (use -Purge para remover tambem)."
        }
        Write-Host 'Nuvra Dock desinstalado.' -ForegroundColor Green
        exit 0
    }

    $TmpDir = Join-Path $env:TEMP ('nuvradock-install-' + [guid]::NewGuid().ToString('N'))

    Write-Host ''
    Write-Host '=== Instalador Nuvra Dock (Windows) ===' -ForegroundColor Cyan

    # 1. Descobrir ultima tag via redirect web (sem cota de REST API)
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
        Write-Host "Baixando $sumsName..."
        Invoke-WebRequest -Uri "$dlBase/$sumsName" -OutFile $sumsPath -UseBasicParsing
        Assert-Sha256FromSums -FilePath $zipPath -SumsPath $sumsPath -AssetName $zipName
        Write-Host 'Integridade SHA-256 verificada.' -ForegroundColor Green

        # 2. Encerrar instancias em execucao
        Get-Process -Name 'NuvraDockAgent','PhoneDeskAgent' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 600

        # 3. Extrair para %LOCALAPPDATA%\NuvraDock\app e remover Mark-of-the-Web
        New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
        Expand-Archive -Path $zipPath -DestinationPath $InstallDir -Force
        Get-ChildItem -Path $InstallDir -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue
        Write-Host "Instalado em: $InstallDir" -ForegroundColor Green

        # 4. Garantir ADB (platform-tools r37.0.3 com verificacao obrigatoria de SHA-256)
        $hasAdb = $null -ne (Get-Command adb.exe -ErrorAction SilentlyContinue) `
            -or (Test-Path (Join-Path $PtDir 'adb.exe')) `
            -or (Test-Path (Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'))
        if (-not $hasAdb) {
            Write-Host 'ADB nao encontrado no PC. Baixando Android Platform Tools r37.0.3...' -ForegroundColor Yellow
            $ptZip = Join-Path $TmpDir 'platform-tools.zip'
            $ptStage = Join-Path $TmpDir 'pt'
            Invoke-WebRequest -Uri $PtUrl -OutFile $ptZip -UseBasicParsing
            Assert-Sha256File -FilePath $ptZip -ExpectedSha256 $PtSha256 -Label 'platform-tools_r37.0.3-win.zip'
            Write-Host 'Integridade SHA-256 do ADB verificada.' -ForegroundColor Green
            Expand-Archive -Path $ptZip -DestinationPath $ptStage -Force
            if (Test-Path $PtDir) { Remove-Item -Recurse -Force $PtDir }
            Move-Item -Path (Join-Path $ptStage 'platform-tools') -Destination $PtDir
            Get-ChildItem -Path $PtDir -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue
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

        # 5b. Atalhos no menu Iniciar e na Area de Trabalho
        foreach ($dir in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('DesktopDirectory'))) {
            if ([string]::IsNullOrWhiteSpace($dir)) { continue }
            try {
                $app = $shell.CreateShortcut((Join-Path $dir 'Nuvra Dock.lnk'))
                $app.TargetPath = $exePath
                $app.WorkingDirectory = $InstallDir
                $app.IconLocation = "$exePath,0"
                $app.Description = 'Nuvra Dock'
                $app.Save()
            } catch { Write-Warning "Nao foi possivel criar o atalho em ${dir}: $($_.Exception.Message)" }
        }
        try { New-Item -ItemType File -Force -Path (Join-Path $LocalDir 'desktop-shortcut.done') | Out-Null } catch { }

        # 6. Iniciar Nuvra Dock Agent
        Write-Host 'Iniciando Nuvra Dock...' -ForegroundColor Cyan
        try {
            Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
            Start-Sleep -Seconds 2
            # Segunda execucao: o agente que ja esta rodando abre o Studio ja logado (codigo de uso unico).
            Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
        } catch {
            Write-Host ''
            Write-Warning "O Windows bloqueou a execucao de $exePath ($($_.Exception.Message))."
            Write-Host 'Causa provavel: Smart App Control (Controle Inteligente de Aplicativos) ou politica WDAC bloqueando executavel open-source sem assinatura paga Authenticode.' -ForegroundColor Yellow
            Write-Host 'Como resolver:' -ForegroundColor Yellow
            Write-Host '  1. Confira Seguranca do Windows > Controle de Aplicativos e do Navegador > Controle Inteligente de Aplicativos.'
            Write-Host '  2. Ou compile/rode direto do codigo-fonte com .NET 10 SDK (dotnet run --project agent/NuvraDock.Agent).'
            throw
        }

        Write-Host ''
        Write-Host 'Nuvra Dock instalado e rodando!' -ForegroundColor Green
        Write-Host '  Studio: clique no icone do Nuvra Dock (bandeja ou atalho no Iniciar)'
        Write-Host '  Proximo passo no Android:'
        Write-Host '    1. Ative Depuracao USB nas Opcoes do Desenvolvedor.'
        Write-Host '    2. Conecte o cabo USB e toque em "Permitir depuracao USB" na tela do celular.'
        Write-Host '    3. O Nuvra Dock instala o app automaticamente e abre o painel via USB.'
        Write-Host '    4. Para uso sem cabo, configure em Geral > Wi-Fi & Tailscale no Studio.'
        Write-Host ''
    } finally {
        Remove-Item -Recurse -Force $TmpDir -ErrorAction SilentlyContinue
    }
} @args
