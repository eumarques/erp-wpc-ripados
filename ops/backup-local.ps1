# Backup do banco do ERP WPC no computador local (desenvolvimento/loja).
# Gera backups\wpc_erp_AAAAMMDD_HHMMSS.dump, confere se o arquivo abre e, se informado,
# copia para uma pasta fora do PC (OneDrive, Google Drive, pen drive...). Mantém os 30 mais recentes.
# Uso: powershell -ExecutionPolicy Bypass -File ops\backup-local.ps1 [-Destino "C:\Users\...\OneDrive\Backup ERP WPC"]
# Restaurar: docker exec -i wpc-erp-db-1 pg_restore -U wpc_erp -d wpc_erp --clean --if-exists < arquivo.dump
param([string]$Destino = '', [int]$Manter = 30)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$pasta = Join-Path $raiz 'backups'
$container = 'wpc-erp-db-1'
New-Item -ItemType Directory -Force $pasta | Out-Null

$nome = "wpc_erp_$(Get-Date -Format 'yyyyMMdd_HHmmss').dump"
$arquivo = Join-Path $pasta $nome
docker exec $container pg_dump -U wpc_erp -d wpc_erp -Fc -f /tmp/backup.dump
if ($LASTEXITCODE -ne 0) { throw 'pg_dump falhou. O Docker Desktop e o banco estão ligados?' }
# Confere: o pg_restore precisa conseguir ler o índice do arquivo e achar os dados das tabelas.
$tabelas = (docker exec $container pg_restore -l /tmp/backup.dump | Select-String 'TABLE DATA' | Measure-Object).Count
if ($LASTEXITCODE -ne 0 -or $tabelas -lt 10) { throw "Backup inválido (tabelas com dados: $tabelas)." }
docker cp "${container}:/tmp/backup.dump" $arquivo
docker exec $container rm -f /tmp/backup.dump
Write-Host "Backup criado: $arquivo ($([math]::Round((Get-Item $arquivo).Length / 1KB)) KB, $tabelas tabelas)" -ForegroundColor Green

if ($Destino) {
    New-Item -ItemType Directory -Force $Destino | Out-Null
    Copy-Item $arquivo $Destino
    Write-Host "Copiado para: $Destino" -ForegroundColor Green
    Get-ChildItem $Destino -Filter 'wpc_erp_*.dump' | Sort-Object Name -Descending | Select-Object -Skip $Manter | Remove-Item
}
Get-ChildItem $pasta -Filter 'wpc_erp_*.dump' | Sort-Object Name -Descending | Select-Object -Skip $Manter | Remove-Item
