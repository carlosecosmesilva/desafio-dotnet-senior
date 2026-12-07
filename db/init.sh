#!/bin/bash
# Executado pelo entrypoint da imagem gvenzl/oracle-free (initdb.d) na primeira subida.
set -e
export NLS_LANG=.AL32UTF8
CONN="NFSE_OWNER/${APP_USER_PASSWORD}@//localhost:1521/FREEPDB1"
INICIO=$(date +%s)
for f in 01_schema 02_pkg_guia 03_pkg_nfse 04_triggers 05_seed_base 06_seed_volume; do
    echo "[init] $f.sql"
    sqlplus -s -L "$CONN" @/opt/nfse/db/$f.sql
done
echo "[init] migrations/002_ch02_unicidade_chave_negocio_rps.sql"
sqlplus -s -L "$CONN" @/opt/nfse/db/migrations/002_ch02_unicidade_chave_negocio_rps.sql
echo "[init] migrations/003_ch02_serializar_numeracao_nfse.sql"
sqlplus -s -L "$CONN" @/opt/nfse/db/migrations/003_ch02_serializar_numeracao_nfse.sql
echo "[init] migrations/004_ch05_recalcular_guia_apos_alterar_nfse.sql"
sqlplus -s -L "$CONN" @/opt/nfse/db/migrations/004_ch05_recalcular_guia_apos_alterar_nfse.sql
echo "[init] migrations/005_cnpj_alfanumerico.sql"
sqlplus -s -L "$CONN" @/opt/nfse/db/migrations/005_cnpj_alfanumerico.sql
echo "[init] concluido em $(( $(date +%s) - INICIO ))s"
