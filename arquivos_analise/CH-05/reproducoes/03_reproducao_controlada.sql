-- Reproducao do cancelamento e recálculo da guia
-- No teste cria-se um contribuinte, uma NFS-e e uma guia identificados por CH05T001.

-- Etapa Inicial - Checagem de dados
-- Checa se a QTD_EXISTENTE é diferente de zero para caso não seja trocar o identificador
SELECT COUNT(*) AS qtd_existente
  FROM contribuintes
 WHERE inscricao_municipal = 'CH05T001';

-- Etapa 1 - Execução
DECLARE
    v_prestador_id NUMBER;
    v_competencia  DATE := TRUNC(SYSDATE, 'MM');
BEGIN
    v_prestador_id := SEQ_CONTRIBUINTES.NEXTVAL;

    INSERT INTO CONTRIBUINTES
        (ID, INSCRICAO_MUNICIPAL, DOCUMENTO, RAZAO_SOCIAL, REGIME, ATIVO)
    VALUES
        (v_prestador_id, 'CH05T001', '99999999999999',
         'Teste controlado CH-05', 'N', 'S');

    INSERT INTO NFSE
        (ID, PRESTADOR_ID, NUMERO, CODIGO_VERIFICACAO, DT_EMISSAO,
         COMPETENCIA, ITEM_SERVICO, DISCRIMINACAO, VALOR_SERVICOS,
         VALOR_DEDUCOES, BASE_CALCULO, ALIQUOTA, VALOR_ISS, ISS_RETIDO,
         TOMADOR_DOCUMENTO, TOMADOR_RAZAO, SITUACAO)
    VALUES
        (SEQ_NFSE.NEXTVAL, v_prestador_id, 1, 'CH05TEST1', SYSDATE,
         v_competencia, '17.01', 'Teste controlado CH-05', 100,
         0, 100, 0.05, 5, 'N',
         '99999999999999', 'Tomador de teste CH-05', 'N');

    PKG_GUIA.RECALCULAR_GUIA(v_prestador_id, v_competencia);
    COMMIT;
EXCEPTION
    WHEN OTHERS THEN
        ROLLBACK;
        RAISE;
END;

-- Etapa 2 - Verifica o resultado
-- Nele é esperado antes do cancelamento: nota N, guia A, valor da guia = 5, total elegivel = 5 e total cancelado = 0.
SELECT p.INSCRICAO_MUNICIPAL,
       n.ID AS NFSE_ID,
       n.NUMERO,
       n.COMPETENCIA,
       n.SITUACAO AS SITUACAO_NFSE,
       n.VALOR_ISS AS ISS_NFSE,
       g.SITUACAO AS SITUACAO_GUIA,
       g.VALOR_ISS AS VALOR_GUIA,
       (SELECT NVL(SUM(x.VALOR_ISS), 0)
          FROM NFSE x
         WHERE x.PRESTADOR_ID = p.ID
           AND x.COMPETENCIA = n.COMPETENCIA
           AND x.SITUACAO = 'N'
           AND x.ISS_RETIDO = 'N') AS TOTAL_ELEGIVEL,
       (SELECT NVL(SUM(x.VALOR_ISS), 0)
          FROM NFSE x
         WHERE x.PRESTADOR_ID = p.ID
           AND x.COMPETENCIA = n.COMPETENCIA
           AND x.SITUACAO = 'C'
           AND x.ISS_RETIDO = 'N') AS TOTAL_CANCELADO
  FROM CONTRIBUINTES p
  JOIN NFSE n
    ON n.PRESTADOR_ID = p.ID
  JOIN GUIAS g
    ON g.PRESTADOR_ID = p.ID
   AND g.COMPETENCIA = n.COMPETENCIA
 WHERE p.INSCRICAO_MUNICIPAL = 'CH05T001'
   AND n.NUMERO = 1;

-- Etapa 3 - Cancelamento executando a mesma procedure de cancelamento usada pelo sistema e confirmando a transacao principal. 
-- O trigger existente pode atualizar a guia em transacao autonoma antes desse commit.
DECLARE
    v_prestador_id NUMBER;
    v_codigo_erro  VARCHAR2(10);
BEGIN
    SELECT ID
      INTO v_prestador_id
      FROM CONTRIBUINTES
     WHERE INSCRICAO_MUNICIPAL = 'CH05T001';

    PKG_NFSE.CANCELAR_NFSE(
        v_prestador_id,
        1,
        'Reproducao controlada CH-05',
        v_codigo_erro
    );

    IF v_codigo_erro IS NOT NULL THEN
        RAISE_APPLICATION_ERROR(-20005, 'Cancelamento recusado: ' || v_codigo_erro);
    END IF;

    COMMIT;
EXCEPTION
    WHEN OTHERS THEN
        ROLLBACK;
        RAISE;
END;

-- Etapa 4 - Selecionando para salvar antes do recalculo e usar como base para analise
SELECT p.INSCRICAO_MUNICIPAL,
       n.ID AS NFSE_ID,
       n.NUMERO,
       n.COMPETENCIA,
       n.SITUACAO AS SITUACAO_NFSE,
       n.VALOR_ISS AS ISS_NFSE,
       g.SITUACAO AS SITUACAO_GUIA,
       g.VALOR_ISS AS VALOR_GUIA,
       (SELECT NVL(SUM(x.VALOR_ISS), 0)
          FROM NFSE x
         WHERE x.PRESTADOR_ID = p.ID
           AND x.COMPETENCIA = n.COMPETENCIA
           AND x.SITUACAO = 'N'
           AND x.ISS_RETIDO = 'N') AS TOTAL_ELEGIVEL,
       (SELECT NVL(SUM(x.VALOR_ISS), 0)
          FROM NFSE x
         WHERE x.PRESTADOR_ID = p.ID
           AND x.COMPETENCIA = n.COMPETENCIA
           AND x.SITUACAO = 'C'
           AND x.ISS_RETIDO = 'N') AS TOTAL_CANCELADO
  FROM CONTRIBUINTES p
  JOIN NFSE n
    ON n.PRESTADOR_ID = p.ID
  JOIN GUIAS g
    ON g.PRESTADOR_ID = p.ID
   AND g.COMPETENCIA = n.COMPETENCIA
 WHERE p.INSCRICAO_MUNICIPAL = 'CH05T001'
   AND n.NUMERO = 1;

-- Etapa 5 - Efetua o recalculo onde é esperado depois deste recálculo: valor da guia = total elegivel = 0.
DECLARE
    v_prestador_id NUMBER;
    v_competencia  DATE;
BEGIN
    SELECT p.ID, n.COMPETENCIA
      INTO v_prestador_id, v_competencia
      FROM CONTRIBUINTES p
      JOIN NFSE n
        ON n.PRESTADOR_ID = p.ID
     WHERE p.INSCRICAO_MUNICIPAL = 'CH05T001'
       AND n.NUMERO = 1;

    PKG_GUIA.RECALCULAR_GUIA(v_prestador_id, v_competencia);
    COMMIT;
EXCEPTION
    WHEN OTHERS THEN
        ROLLBACK;
        RAISE;
END;

-- Verifica o resultado da Etapa 5 onde é esperado: situacao C, valor da guia 0, total elegivel 0 e total cancelado 5.
SELECT p.INSCRICAO_MUNICIPAL,
       n.ID AS NFSE_ID,
       n.NUMERO,
       n.COMPETENCIA,
       n.SITUACAO AS SITUACAO_NFSE,
       n.VALOR_ISS AS ISS_NFSE,
       g.SITUACAO AS SITUACAO_GUIA,
       g.VALOR_ISS AS VALOR_GUIA,
       (SELECT NVL(SUM(x.VALOR_ISS), 0)
          FROM NFSE x
         WHERE x.PRESTADOR_ID = p.ID
           AND x.COMPETENCIA = n.COMPETENCIA
           AND x.SITUACAO = 'N'
           AND x.ISS_RETIDO = 'N') AS TOTAL_ELEGIVEL,
       (SELECT NVL(SUM(x.VALOR_ISS), 0)
          FROM NFSE x
         WHERE x.PRESTADOR_ID = p.ID
           AND x.COMPETENCIA = n.COMPETENCIA
           AND x.SITUACAO = 'C'
           AND x.ISS_RETIDO = 'N') AS TOTAL_CANCELADO
  FROM CONTRIBUINTES p
  JOIN NFSE n
    ON n.PRESTADOR_ID = p.ID
  JOIN GUIAS g
    ON g.PRESTADOR_ID = p.ID
   AND g.COMPETENCIA = n.COMPETENCIA
 WHERE p.INSCRICAO_MUNICIPAL = 'CH05T001'
   AND n.NUMERO = 1;

-- Etapa Final - Limpeza após execução das etapas anteriores removendo os registros de testes da INSCRICAO_MUNICIPAL = 'CH05T001';
DELETE FROM GUIAS
 WHERE PRESTADOR_ID IN (
       SELECT ID
         FROM CONTRIBUINTES
        WHERE INSCRICAO_MUNICIPAL = 'CH05T001'
 );

DELETE FROM NFSE
 WHERE PRESTADOR_ID IN (
       SELECT ID
         FROM CONTRIBUINTES
        WHERE INSCRICAO_MUNICIPAL = 'CH05T001'
 );

DELETE FROM CONTRIBUINTES
 WHERE INSCRICAO_MUNICIPAL = 'CH05T001';

COMMIT;

-- Após tudo ser limpo efetuo novamente a validação de quantidade restante para verificar se não ficou sujeira no banco
SELECT COUNT(*) AS qtd_restante
  FROM CONTRIBUINTES
 WHERE INSCRICAO_MUNICIPAL = 'CH05T001';
