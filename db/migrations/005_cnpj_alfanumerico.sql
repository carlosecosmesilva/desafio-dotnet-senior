SET DEFINE OFF
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT FAILURE ROLLBACK

-- Mantem a coluna NUMBER legada e evita reescrever os RPS historicos.
ALTER TABLE RPS
    ADD (TOMADOR_CNPJ_TEXTO VARCHAR2(14));

DECLARE
    v_tipo USER_TAB_COLUMNS.DATA_TYPE%TYPE;
    v_tamanho USER_TAB_COLUMNS.DATA_LENGTH%TYPE;
BEGIN
    SELECT DATA_TYPE, DATA_LENGTH
      INTO v_tipo, v_tamanho
      FROM USER_TAB_COLUMNS
     WHERE TABLE_NAME = 'RPS'
       AND COLUMN_NAME = 'TOMADOR_CNPJ_TEXTO';

    IF v_tipo <> 'VARCHAR2' OR v_tamanho < 14 THEN
        RAISE_APPLICATION_ERROR(
            -20006,
            'Migration CNPJ alfanumerico falhou: coluna textual do tomador invalida.');
    END IF;
END;
/

EXIT SUCCESS
