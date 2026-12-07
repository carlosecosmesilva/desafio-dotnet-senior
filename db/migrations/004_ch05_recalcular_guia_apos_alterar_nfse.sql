SET DEFINE OFF
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT FAILURE ROLLBACK

CREATE OR REPLACE TRIGGER TRG_NFSE_SITUACAO_GUIA
FOR UPDATE OF SITUACAO ON NFSE
COMPOUND TRIGGER
    TYPE t_chave IS RECORD (
        prestador_id NFSE.PRESTADOR_ID%TYPE,
        competencia  NFSE.COMPETENCIA%TYPE
    );
    TYPE t_chaves IS TABLE OF t_chave INDEX BY VARCHAR2(64);

    g_chaves t_chaves;

    PROCEDURE adicionar_chave(
        p_prestador_id NFSE.PRESTADOR_ID%TYPE,
        p_competencia  NFSE.COMPETENCIA%TYPE
    ) IS
        v_chave VARCHAR2(64);
    BEGIN
        v_chave :=
            TO_CHAR(p_prestador_id, 'TM9', 'NLS_NUMERIC_CHARACTERS=''.,''')
            || '|'
            || TO_CHAR(p_competencia, 'YYYYMMDDHH24MISS');

        IF NOT g_chaves.EXISTS(v_chave) THEN
            g_chaves(v_chave).prestador_id := p_prestador_id;
            g_chaves(v_chave).competencia := p_competencia;
        END IF;
    END adicionar_chave;

    AFTER EACH ROW IS
    BEGIN
        IF NVL(:OLD.SITUACAO, '#') <> NVL(:NEW.SITUACAO, '#') THEN
            adicionar_chave(:OLD.PRESTADOR_ID, :OLD.COMPETENCIA);
            adicionar_chave(:NEW.PRESTADOR_ID, :NEW.COMPETENCIA);
        END IF;
    END AFTER EACH ROW;

    AFTER STATEMENT IS
        v_chave VARCHAR2(64);
    BEGIN
        v_chave := g_chaves.FIRST;
        WHILE v_chave IS NOT NULL LOOP
            PKG_GUIA.recalcular_guia(
                g_chaves(v_chave).prestador_id,
                g_chaves(v_chave).competencia
            );
            v_chave := g_chaves.NEXT(v_chave);
        END LOOP;
    END AFTER STATEMENT;
END;
/

SHOW ERRORS TRIGGER TRG_NFSE_SITUACAO_GUIA

DECLARE
    v_status USER_TRIGGERS.STATUS%TYPE;
BEGIN
    SELECT STATUS
      INTO v_status
      FROM USER_TRIGGERS
     WHERE TRIGGER_NAME = 'TRG_NFSE_SITUACAO_GUIA';

    IF v_status <> 'ENABLED' THEN
        RAISE_APPLICATION_ERROR(
            -20005,
            'Migration CH-05 falhou: trigger de recálculo não está habilitado.');
    END IF;
END;
/

EXIT SUCCESS
