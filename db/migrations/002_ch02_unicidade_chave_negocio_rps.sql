SET DEFINE OFF
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT FAILURE ROLLBACK

DECLARE
    v_series_nulas PLS_INTEGER;
    v_chaves_duplicadas PLS_INTEGER;
BEGIN
    SELECT COUNT(*)
      INTO v_series_nulas
      FROM RPS
     WHERE SERIE IS NULL;

    IF v_series_nulas > 0 THEN
        RAISE_APPLICATION_ERROR(
            -20002,
            'Migracao CH-02 abortada: existem RPS sem serie; revisar antes de aplicar.');
    END IF;

    SELECT COUNT(*)
      INTO v_chaves_duplicadas
      FROM (
            SELECT PRESTADOR_ID, SERIE, NUMERO
              FROM RPS
             GROUP BY PRESTADOR_ID, SERIE, NUMERO
            HAVING COUNT(*) > 1
           );

    IF v_chaves_duplicadas > 0 THEN
        RAISE_APPLICATION_ERROR(
            -20003,
            'Migracao CH-02 abortada: existem chaves de RPS duplicadas; revisar antes de aplicar.');
    END IF;
END;
/

ALTER TABLE RPS
    MODIFY (SERIE CONSTRAINT NN_RPS_SERIE NOT NULL);

ALTER TABLE RPS
    ADD CONSTRAINT UK_RPS_PRESTADOR_SERIE_NUMERO
    UNIQUE (PRESTADOR_ID, SERIE, NUMERO)
    USING INDEX IX_RPS_PRESTADOR_NUM;

EXIT SUCCESS
