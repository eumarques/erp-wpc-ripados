# Sobe o ERP WPC localmente (desenvolvimento): Docker/PostgreSQL, API e UI, e abre o navegador.
# Uso: atalho "ERP WPC" na área de trabalho, ou: powershell -ExecutionPolicy Bypass -File ops\iniciar-local.ps1
# 'Continue': no PowerShell 5.1, saída em stderr de docker/dotnet viraria erro fatal com 'Stop'.
$ErrorActionPreference = 'Continue'
$raiz = Split-Path -Parent $PSScriptRoot
$Host.UI.RawUI.WindowTitle = 'ERP WPC - iniciando'

function Test-Porta([int]$porta) {
    # O ng serve pode escutar só em ::1 (IPv6) ou em 0.0.0.0 (IPv4); por isso testa os dois endereços.
    foreach ($ip in '127.0.0.1', '::1') {
        try { $c = New-Object Net.Sockets.TcpClient($ip, $porta); $c.Close(); return $true } catch { }
    }
    return $false
}
function Wait-Porta([int]$porta, [string]$nome, [int]$segundos) {
    Write-Host "Aguardando $nome (porta $porta)..." -NoNewline
    for ($i = 0; $i -lt $segundos; $i++) {
        if (Test-Porta $porta) { Write-Host ' ok' -ForegroundColor Green; return }
        Start-Sleep -Seconds 1; Write-Host '.' -NoNewline
    }
    throw "$nome não respondeu na porta $porta em $segundos s."
}

try {
    # 0) Navegador já no clique: se a interface está no ar, vai direto; senão abre a página
    #    "Iniciando..." (ops/carregando.html), que entra no sistema sozinha quando ele responder.
    if (Test-Porta 4200) { Start-Process 'http://localhost:4200' }
    else { Start-Process (Join-Path $PSScriptRoot 'carregando.html') }

    # 1) Docker Desktop
    docker info *> $null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'Abrindo o Docker Desktop...'
        Start-Process 'C:\Program Files\Docker\Docker\Docker Desktop.exe'
        Write-Host 'Aguardando o Docker...' -NoNewline
        for ($i = 0; $i -lt 120; $i++) {
            Start-Sleep -Seconds 2; docker info *> $null
            if ($LASTEXITCODE -eq 0) { break }; Write-Host '.' -NoNewline
        }
        if ($LASTEXITCODE -ne 0) { throw 'O Docker não iniciou a tempo.' }
        Write-Host ' ok' -ForegroundColor Green
    }

    # 2) PostgreSQL
    Write-Host 'Subindo o PostgreSQL...'
    Push-Location $raiz
    docker compose up -d --wait
    $ok = $LASTEXITCODE; Pop-Location
    if ($ok -ne 0) { throw 'Falha ao subir o banco (docker compose).' }

    # 3) API (janela própria). Release: código otimizado e não trava bin/Debug usado pelos testes.
    if (Test-Porta 5270) { Write-Host 'API já está rodando.' }
    else {
        Start-Process powershell -WorkingDirectory "$raiz\backend" -ArgumentList '-NoExit', '-Command',
            "`$Host.UI.RawUI.WindowTitle='ERP WPC - API'; dotnet run -c Release --project src/WpcErp.Api --launch-profile http"
    }

    # 4) Interface (janela própria).
    #    --configuration production: JavaScript otimizado (sem as verificações extras do modo dev).
    #    --host '::': IPv6 + IPv4 ao mesmo tempo — 'localhost' conecta na hora e os vendedores
    #    da rede local continuam acessando pelo IP do PC.
    if (Test-Porta 4200) { Write-Host 'Interface já está rodando.' }
    else {
        Start-Process powershell -WorkingDirectory "$raiz\frontend" -ArgumentList '-NoExit', '-Command',
            "`$Host.UI.RawUI.WindowTitle='ERP WPC - Interface'; npx ng serve --configuration production --host '::'"
    }

    Wait-Porta 5270 'API' 180
    Wait-Porta 4200 'Interface' 240
    Write-Host 'Sistema no ar: http://localhost:4200  (para parar, feche as janelas "ERP WPC - API" e "ERP WPC - Interface")' -ForegroundColor Green
    Start-Sleep -Seconds 5
}
catch {
    Write-Host "`nERRO: $($_.Exception.Message)" -ForegroundColor Red
    Read-Host 'Pressione Enter para fechar'
}
