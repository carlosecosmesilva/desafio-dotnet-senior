SET DEFINE OFF
SET SERVEROUTPUT ON
WHENEVER SQLERROR EXIT FAILURE ROLLBACK

-- Substitui o calculo da guia sem alterar a especificacao do package.
CREATE OR REPLACE PACKAGE BODY PKG_GUIA AS

    PROCEDURE recalcular_guia(p_prestador_id NUMBER, p_competencia DATE) IS
        v_venc DATE := ADD_MONTHS(TRUNC(p_competencia, 'MM'), 1) + 9;
    BEGIN
        MERGE INTO GUIAS g
        USING (SELECT p_prestador_id AS PRESTADOR_ID,
                      p_competencia  AS COMPETENCIA,
                      NVL(SUM(n.VALOR_ISS), 0) AS VALOR
                 FROM NFSE n
                WHERE n.PRESTADOR_ID = p_prestador_id
                  AND n.COMPETENCIA  = p_competencia
                  AND n.SITUACAO     = 'N'
                  AND n.ISS_RETIDO   = 'N') s
           ON (g.PRESTADOR_ID = s.PRESTADOR_ID AND g.COMPETENCIA = s.COMPETENCIA)
         WHEN MATCHED THEN
              UPDATE SET g.VALOR_ISS = s.VALOR, g.DT_ATUALIZACAO = SYSDATE
               WHERE g.SITUACAO = 'A'
         WHEN NOT MATCHED THEN
              INSERT (ID, PRESTADOR_ID, COMPETENCIA, VALOR_ISS, SITUACAO, DT_VENCIMENTO, DT_ATUALIZACAO)
              VALUES (SEQ_GUIAS.NEXTVAL, s.PRESTADOR_ID, s.COMPETENCIA, s.VALOR, 'A', v_venc, SYSDATE);
    END recalcular_guia;

END PKG_GUIA;
/

SHOW ERRORS PACKAGE BODY PKG_GUIA

DECLARE
    v_status USER_OBJECTS.STATUS%TYPE;
BEGIN
    SELECT STATUS
      INTO v_status
      FROM USER_OBJECTS
     WHERE OBJECT_NAME = 'PKG_GUIA'
       AND OBJECT_TYPE = 'PACKAGE BODY';

    IF v_status <> 'VALID' THEN
        RAISE_APPLICATION_ERROR(-20001, 'O corpo do package PKG_GUIA nao esta valido');
    END IF;
END;
/

DECLARE
    v_guias_corrigidas PLS_INTEGER;
BEGIN
    MERGE INTO GUIAS g
    USING (
        SELECT g.PRESTADOR_ID,
               g.COMPETENCIA,
               g.VALOR_ISS AS VALOR_ATUAL,
               NVL(SUM(n.VALOR_ISS), 0) AS VALOR_CORRETO,
               SUM(ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2))
                   AS VALOR_CALCULADO_ANTERIOR
          FROM GUIAS g
          JOIN NFSE n
            ON n.PRESTADOR_ID = g.PRESTADOR_ID
           AND n.COMPETENCIA = g.COMPETENCIA
         WHERE g.SITUACAO = 'A'
           AND n.SITUACAO = 'N'
           AND n.ISS_RETIDO = 'N'
         GROUP BY g.PRESTADOR_ID, g.COMPETENCIA, g.VALOR_ISS
        HAVING g.VALOR_ISS =
                   SUM(ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2))
           AND g.VALOR_ISS <> NVL(SUM(n.VALOR_ISS), 0)
    ) s
       ON (g.PRESTADOR_ID = s.PRESTADOR_ID AND g.COMPETENCIA = s.COMPETENCIA)
     WHEN MATCHED THEN
          UPDATE SET g.VALOR_ISS = s.VALOR_CORRETO,
                     g.DT_ATUALIZACAO = SYSDATE
           WHERE g.SITUACAO = 'A'
             AND g.VALOR_ISS = s.VALOR_ATUAL;

    v_guias_corrigidas := SQL%ROWCOUNT;
    COMMIT;
    DBMS_OUTPUT.PUT_LINE('Guias abertas corrigidas: ' || v_guias_corrigidas);
EXCEPTION
    WHEN OTHERS THEN
        ROLLBACK;
        RAISE;
END;
/

-- Nao ha rollback: restaurar o package ou os valores anteriores das guias
-- reintroduziria a cobranca indevida confirmada. Se necessario, aplique uma nova correcao.
EXIT SUCCESS
