#!/bin/sh
# Laço do contêiner de backup: backup + teste de restauração a cada BACKUP_INTERVALO_HORAS.
# Uma falha é registrada no log (e no arquivo ULTIMO_STATUS) sem derrubar o contêiner.
INTERVALO=$(( ${BACKUP_INTERVALO_HORAS:-24} * 3600 ))

while true; do
  if sh /scripts/backup.sh && sh /scripts/testar-restauracao.sh; then
    echo "OK $(date -Iseconds)" > /backups/ULTIMO_STATUS
  else
    echo "FALHA $(date -Iseconds) — verifique os logs do contêiner de backup" | tee /backups/ULTIMO_STATUS
  fi
  sleep "$INTERVALO"
done
