[CmdletBinding()]
param(
    [ValidateSet('Demo', 'Local', 'Test')]
    [string]$Mode = 'Demo'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$desktopDirectories = @()
if ($env:ProgramFiles) {
    $desktopDirectories += Join-Path $env:ProgramFiles 'Docker\Docker'
}
if ($env:LOCALAPPDATA) {
    $desktopDirectories += Join-Path $env:LOCALAPPDATA 'Programs\Docker\Docker'
}

function Find-Docker {
    $command = Get-Command docker -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($command) { return $command.Source }

    foreach ($directory in $desktopDirectories) {
        $path = Join-Path $directory 'resources\bin\docker.exe'
        if (Test-Path -LiteralPath $path -PathType Leaf) { return $path }
    }
}

function Find-DockerDesktop {
    foreach ($directory in $desktopDirectories) {
        $path = Join-Path $directory 'Docker Desktop.exe'
        if (Test-Path -LiteralPath $path -PathType Leaf) { return $path }
    }
}

function Get-DockerEngine([string]$Docker) {
    if (-not $Docker) { return }
    $ErrorActionPreference = 'Continue'
    $result = & $Docker info --format '{{.OSType}}' 2>&1
    if ($LASTEXITCODE -eq 0) {
        return $result | Where-Object { $_ -in @('linux', 'windows') } | Select-Object -Last 1
    }

    $details = $result -join [Environment]::NewLine
    if ($details -match 'permission denied while trying to connect|docker_engine.*(?:access is denied|acesso negado)') {
        throw "O acesso ao Docker Engine foi negado nesta sessão.$([Environment]::NewLine)$details"
    }
}

function Invoke-ElevatedInstaller([string]$File, [string[]]$Arguments, [string]$Name) {
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -Verb RunAs -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -in @(1641, 3010)) {
        throw "Reinicie o Windows para concluir a instalação de $Name e execute o setup novamente."
    }
    if ($process.ExitCode -ne 0) {
        throw "A instalação de $Name terminou com o código $($process.ExitCode)."
    }
}

function Install-DockerDesktop {
    $architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    $installerArchitecture = switch ($architecture) {
        'X64' { 'amd64' }
        'Arm64' { 'arm64' }
        default { throw "O Docker Desktop não oferece suporte à arquitetura $architecture neste setup." }
    }

    $wsl = Get-Command wsl.exe -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if (-not $wsl) {
        throw 'O WSL não está disponível. Use uma versão do Windows compatível com o Docker Desktop.'
    }

    & $wsl.Source --status 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'Instalando o WSL 2.'
        Invoke-ElevatedInstaller $wsl.Source @('--install', '--no-distribution') 'WSL 2'
        & $wsl.Source --status 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw 'O WSL ainda está indisponível. Reinicie o Windows após a instalação e execute o setup novamente.'
        }
    }

    $wslVersionLine = & $wsl.Source --version 2>$null | Select-Object -First 1
    $wslVersionLine = ([string]$wslVersionLine).Replace([string][char]0, '')
    if ($wslVersionLine -notmatch '\d+\.\d+\.\d+(?:\.\d+)?' -or [version]::Parse($Matches[0]) -lt [version]'2.1.5') {
        Write-Host 'Atualizando o WSL 2.'
        Invoke-ElevatedInstaller $wsl.Source @('--update') 'WSL 2'
    }

    $installer = Join-Path ([IO.Path]::GetTempPath()) "sauru-docker-$([guid]::NewGuid().ToString('N')).exe"
    try {
        Write-Host 'Baixando o instalador oficial do Docker Desktop.'
        $download = "https://desktop.docker.com/win/main/$installerArchitecture/Docker%20Desktop%20Installer.exe"
        Invoke-WebRequest -Uri $download -OutFile $installer -UseBasicParsing
        $signature = Get-AuthenticodeSignature -LiteralPath $installer
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '(?:^|,\s*)O=Docker Inc\.?(?:,|$)') {
            throw 'A assinatura do instalador do Docker Desktop não pôde ser validada.'
        }
        Invoke-ElevatedInstaller $installer @('install', '--quiet', '--backend=wsl-2') 'Docker Desktop'
    } finally {
        if (Test-Path -LiteralPath $installer -PathType Leaf) { Remove-Item -LiteralPath $installer -Force }
    }
}

$docker = Find-Docker
$engine = Get-DockerEngine $docker
if (-not $engine) {
    if ($env:OS -ne 'Windows_NT') {
        throw 'Inicie o Docker Engine com o plugin Docker Compose e execute o setup novamente.'
    }

    $desktop = Find-DockerDesktop
    if (-not $desktop) {
        Install-DockerDesktop
        $desktop = Find-DockerDesktop
    }
    if (-not $desktop) {
        throw 'O Docker Desktop ainda não está disponível. Conclua a instalação e execute o setup novamente.'
    }

    Write-Host 'Abrindo o Docker Desktop. Conclua a configuração inicial se ela for exibida.'
    Start-Process -FilePath $desktop -WindowStyle Normal
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $docker = Find-Docker
        $engine = Get-DockerEngine $docker
        if ($engine) { break }
        Start-Sleep -Seconds 3
    } while ($timer.Elapsed.TotalSeconds -lt 180)

    if (-not $engine) {
        throw 'O Docker Engine não ficou pronto. Confira o estado do Docker Desktop e execute o setup novamente.'
    }
}
if ($engine -ne 'linux') {
    throw 'Selecione contêineres Linux no Docker Desktop para executar o SAURU.'
}

& $docker compose version --short | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'O Docker Compose não está disponível. Atualize o Docker Desktop ou instale o plugin Docker Compose.'
}

Push-Location $PSScriptRoot
$savedDemoVariables = @{}
try {
    if ($Mode -eq 'Test') {
        $compose = @('compose', '-f', 'docker-compose.test.yml', '-p', "suro-tests-$PID")
        $failures = @()
        try {
            foreach ($service in @('api-tests', 'flutter-tests')) {
                & $docker @compose run --rm --build $service
                if ($LASTEXITCODE -ne 0) { $failures += $service }
            }
        } finally {
            & $docker @compose down
            if ($LASTEXITCODE -ne 0) { $failures += 'desligamento do projeto de testes' }
        }
        if ($failures.Count -gt 0) {
            throw "Falha ao executar $($failures -join ', ')."
        }
        return
    }

    $compose = @('compose')
    if ($Mode -eq 'Demo') {
        # Compose dá precedência ao ambiente do terminal sobre o arquivo de configuração.
        foreach ($line in Get-Content -LiteralPath 'compose.demo.env') {
            if ($line -match '^(?<key>[A-Z_][A-Z_0-9]*)=') {
                $path = "Env:$($Matches['key'])"
                $savedDemoVariables[$path] = Get-Item -LiteralPath $path -ErrorAction SilentlyContinue
                Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue
            }
        }
        $compose += @('--env-file', 'compose.demo.env', '-p', 'suro-demo')
    }
    & $docker @compose up --build -d --wait --wait-timeout 300
    if ($LASTEXITCODE -ne 0) {
        throw 'Falha ao preparar o SAURU. Consulte a saída do Docker Compose acima.'
    }

    if ($Mode -eq 'Demo') {
        $healthJson = & $docker @compose exec -T web wget -qO- http://127.0.0.1/api/health
        if ($LASTEXITCODE -ne 0) {
            throw 'O painel subiu, mas a verificação da API falhou.'
        }
        $health = ($healthJson -join [Environment]::NewLine) | ConvertFrom-Json
        if (-not $health.data_loaded) {
            throw 'A API está disponível, mas a carga de dados sintéticos ainda não foi concluída.'
        }
    }

    $binding = & $docker @compose port web 80 | Select-Object -First 1
    if ($LASTEXITCODE -ne 0 -or $binding -notmatch '^(?<address>.+):(?<port>[0-9]+)$') {
        throw 'O Docker Compose não informou a porta do painel.'
    }
    $address = $Matches['address']
    if ($address -in @('0.0.0.0', '[::]')) { $address = '127.0.0.1' }
    $port = $Matches['port']
    Write-Host "Painel do SAURU disponível em http://$($address):$port"
} finally {
    foreach ($path in $savedDemoVariables.Keys) {
        if ($null -ne $savedDemoVariables[$path]) {
            Set-Item -LiteralPath $path -Value $savedDemoVariables[$path].Value
        }
    }
    Pop-Location
}
