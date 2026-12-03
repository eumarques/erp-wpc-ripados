#!/bin/sh
# Gera um backup (pg_dump formato custom, compactado) e remove os mais antigos que a retenção.
# Usa PGHOST/PGUSER/PGPASSWORD/PGDATABASE do ambiente. Saída: /backups/wpc_erp_AAAAMMDD_HHMMSS.dump
set -eu

DESTINO=/backups
RETENCAO=${BACKUP_RETENCAO_DIAS:-30}
ARQUIVO="$DESTINO/${PGDATABASE}_$(date +%Y%m%d_%H%M%S).dump"

mkdir -p "$DESTINO"
echo "[backup] iniciando: $ARQUIVO"
pg_dump --format=custom --compress=9 --no-owner --file="$ARQUIVO.parcial"
mv "$ARQUIVO.parcial" "$ARQUIVO"          # só aparece completo (evita restaurar arquivo pela metade)
chmod 600 "$ARQUIVO"
echo "[backup] concluído: $(du -h "$ARQUIVO" | cut -f1)"

find "$DESTINO" -name "${PGDATABASE}_*.dump" -type f -mtime +"$RETENCAO" -print -delete | sed 's/^/[backup] removido (retenção): /'
