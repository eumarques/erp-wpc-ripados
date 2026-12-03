#!/bin/sh
# Restaura o backup mais recente (ou o informado) em um banco temporário e valida o conteúdo.
# Falha (exit != 0) se a restauração não funcionar — um backup que não restaura não é backup.
set -eu

ARQUIVO=${1:-$(ls -1t /backups/"${PGDATABASE}"_*.dump 2>/dev/null | head -n 1)}
[ -n "$ARQUIVO" ] && [ -f "$ARQUIVO" ] || { echo "[restauracao] nenhum backup encontrado"; exit 1; }

TESTE="restauracao_teste_$(date +%s)"
echo "[restauracao] testando $ARQUIVO em $TESTE"
trap 'dropdb --if-exists "$TESTE" >/dev/null 2>&1 || true' EXIT

createdb "$TESTE"
pg_restore --no-owner --exit-on-error --dbname="$TESTE" "$ARQUIVO"

consulta() { psql -d "$TESTE" -tAc "$1"; }
TABELAS=$(consulta "select count(*) from information_schema.tables where table_schema='public'")
MIGRATIONS=$(consulta "select count(*) from \"__EFMigrationsHistory\"")
ORIGEM_VENDAS=$(psql -tAc 'select count(*) from "Vendas"')
RESTAURADO_VENDAS=$(consulta 'select count(*) from "Vendas"')
ADMINS=$(consulta "select count(*) from \"AspNetUserRoles\" ur join \"AspNetRoles\" r on r.\"Id\" = ur.\"RoleId\" where r.\"Name\" = 'Administrador'")

echo "[restauracao] tabelas=$TABELAS migrations=$MIGRATIONS vendas(backup)=$RESTAURADO_VENDAS vendas(atual)=$ORIGEM_VENDAS admins=$ADMINS"
[ "$TABELAS" -ge 25 ] || { echo "[restauracao] FALHA: tabelas ausentes"; exit 1; }
[ "$MIGRATIONS" -ge 1 ] || { echo "[restauracao] FALHA: histórico de migrations vazio"; exit 1; }
[ "$ADMINS" -ge 1 ] || { echo "[restauracao] FALHA: nenhum administrador no backup"; exit 1; }
[ "$RESTAURADO_VENDAS" -le "$ORIGEM_VENDAS" ] || { echo "[restauracao] FALHA: backup com mais vendas que a base atual"; exit 1; }
echo "[restauracao] OK"
