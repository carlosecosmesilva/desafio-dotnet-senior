-- Verificado o ID e confirmando quem é o prestador da nota.
-- ID = 1, INSCRICAO_MUNICIPAL = 10000001, REGIME = N

SELECT ID, INSCRICAO_MUNICIPAL, REGIME
FROM CONTRIBUINTES
WHERE INSCRICAO_MUNICIPAL = '10000001';

-- Comparação de notas com a guia da competência para os casos reportados
--ISS_REGISTRADO_NAS_NOTAS: 1028.81
--ISS_RECALCULADO: 1028.86
--VALOR_GUIA: 1028.86

SELECT p.INSCRICAO_MUNICIPAL,
       n.COMPETENCIA,
       COUNT(*) AS QTD_NOTAS,
       SUM(n.VALOR_ISS) AS ISS_REGISTRADO_NAS_NOTAS,
       SUM(ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2))
           AS ISS_RECALCULADO,
       MAX(g.VALOR_ISS) AS VALOR_GUIA,
       MAX(g.VALOR_ISS) - SUM(n.VALOR_ISS) AS DIF_GUIA_VS_NOTAS,
       MAX(g.VALOR_ISS)
           - SUM(ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2))
           AS DIF_GUIA_VS_RECALCULO
FROM NFSE n
JOIN CONTRIBUINTES p
  ON p.ID = n.PRESTADOR_ID
LEFT JOIN GUIAS g
  ON g.PRESTADOR_ID = n.PRESTADOR_ID
 AND g.COMPETENCIA = n.COMPETENCIA
WHERE p.INSCRICAO_MUNICIPAL = '10000001'
  AND n.COMPETENCIA = DATE '2026-09-01'
  AND n.SITUACAO = 'N'
  AND n.ISS_RETIDO = 'N'
GROUP BY p.INSCRICAO_MUNICIPAL, n.COMPETENCIA;

-- Localizando as notas que divergem para analisar item a item
-- NFSE.ID (Notas) = 16, 17, 18, 19, 20
-- Data de Emissão da primeira nota (ID = 16) que divergiu = 2026-09-21 10:00:00.000
-- Diferença = 0.01 em todas as notas
SELECT p.INSCRICAO_MUNICIPAL,
       n.ID AS NFSE_ID,
       n.NUMERO,
       n.DT_EMISSAO,
       n.COMPETENCIA,
       n.VALOR_SERVICOS,
       n.VALOR_DEDUCOES,
       n.ALIQUOTA,
       n.VALOR_ISS AS ISS_DA_NOTA,
       ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2)
           AS ISS_RECALCULADO,
       ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2)
           - n.VALOR_ISS AS DIFERENCA
FROM NFSE n
JOIN CONTRIBUINTES p
  ON p.ID = n.PRESTADOR_ID
WHERE p.INSCRICAO_MUNICIPAL = '10000001'
  AND n.COMPETENCIA = DATE '2026-09-01'
  AND n.SITUACAO = 'N'
  AND n.ISS_RETIDO = 'N'
  AND n.VALOR_ISS <>
      ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2)
ORDER BY n.NUMERO;

--Quantos contribuintes foram afetados, e em quanto?
-- Analisando no mês 08 diferença está em 0,01 já no mês 09 está em 0,05 e por fim no mês 10 está em 0,02 de n prestadores
WITH NOTAS AS (
    SELECT PRESTADOR_ID,
           COMPETENCIA,
           SUM(VALOR_ISS) AS ISS_NOTAS,
           SUM(ROUND((VALOR_SERVICOS - VALOR_DEDUCOES) * ALIQUOTA, 2))
               AS ISS_RECALCULADO
    FROM NFSE
    WHERE SITUACAO = 'N'
      AND ISS_RETIDO = 'N'
    GROUP BY PRESTADOR_ID, COMPETENCIA
),
COMPARACAO AS (
    SELECT n.PRESTADOR_ID,
           n.COMPETENCIA,
           n.ISS_NOTAS,
           n.ISS_RECALCULADO,
           g.VALOR_ISS AS ISS_GUIA
    FROM NOTAS n
    LEFT JOIN GUIAS g
      ON g.PRESTADOR_ID = n.PRESTADOR_ID
     AND g.COMPETENCIA = n.COMPETENCIA
)
SELECT TO_CHAR(COMPETENCIA, 'YYYY-MM') AS MES,
       COUNT(DISTINCT CASE
           WHEN ISS_GUIA IS NOT NULL AND ISS_GUIA <> ISS_NOTAS
           THEN PRESTADOR_ID
       END) AS PRESTADORES_GUIA_DIFERENTE_DAS_NOTAS,
       SUM(CASE
           WHEN ISS_GUIA IS NOT NULL AND ISS_GUIA <> ISS_NOTAS
           THEN ABS(ISS_GUIA - ISS_NOTAS)
           ELSE 0
       END) AS DIFERENCA_ABSOLUTA,
       SUM(CASE
           WHEN ISS_GUIA IS NOT NULL AND ISS_GUIA <> ISS_NOTAS
           THEN ISS_GUIA - ISS_NOTAS
           ELSE 0
       END) AS DIFERENCA_LIQUIDA,
       COUNT(DISTINCT CASE
           WHEN ISS_GUIA IS NOT NULL AND ISS_GUIA <> ISS_RECALCULADO
           THEN PRESTADOR_ID
       END) AS PRESTADORES_GUIA_DIFERENTE_DO_RECALCULO,
       COUNT(DISTINCT CASE
           WHEN ISS_GUIA IS NULL THEN PRESTADOR_ID
       END) AS PRESTADORES_SEM_GUIA
FROM COMPARACAO
GROUP BY TO_CHAR(COMPETENCIA, 'YYYY-MM')
HAVING SUM(CASE
    WHEN ISS_GUIA IS NULL
      OR ISS_GUIA <> ISS_NOTAS
      OR ISS_GUIA <> ISS_RECALCULADO
    THEN 1
    ELSE 0
END) > 0
ORDER BY MES;


--Verificando em quais competências aparecem a diferença
-- Analisando o prestador da inscrição municipal reportada a diferença é somente no mês 09
WITH POR_COMPETENCIA AS (
    SELECT n.PRESTADOR_ID,
           n.COMPETENCIA,
           COUNT(*) AS QTD_NOTAS,
           SUM(n.VALOR_ISS) AS ISS_NOTAS,
           SUM(ROUND((n.VALOR_SERVICOS - n.VALOR_DEDUCOES) * n.ALIQUOTA, 2))
               AS ISS_RECALCULADO
    FROM NFSE n
    JOIN CONTRIBUINTES p
      ON p.ID = n.PRESTADOR_ID
    WHERE p.INSCRICAO_MUNICIPAL = '10000001'
      AND n.SITUACAO = 'N'
      AND n.ISS_RETIDO = 'N'
    GROUP BY n.PRESTADOR_ID, n.COMPETENCIA
)
SELECT TO_CHAR(a.COMPETENCIA, 'YYYY-MM') AS MES,
       a.QTD_NOTAS,
       a.ISS_NOTAS,
       a.ISS_RECALCULADO,
       g.VALOR_ISS AS ISS_GUIA,
       g.VALOR_ISS - a.ISS_NOTAS AS DIF_GUIA_VS_NOTAS,
       g.VALOR_ISS - a.ISS_RECALCULADO AS DIF_GUIA_VS_RECALCULO
FROM POR_COMPETENCIA a
LEFT JOIN GUIAS g
  ON g.PRESTADOR_ID = a.PRESTADOR_ID
 AND g.COMPETENCIA = a.COMPETENCIA
ORDER BY a.COMPETENCIA;


-- Extraindo as inscrições municipais dos prestadores em questão para outros casos de diferença
-- INSCRICAO_MUNICIPAL IN (10000013, 10000001, 10000002)
-- Meses respectivamente 08, 09, 10 
-- DIF Respectivamente 0,01, 0,05, 0,02
WITH NOTAS AS (
    SELECT PRESTADOR_ID,
           COMPETENCIA,
           SUM(VALOR_ISS) AS ISS_NOTAS,
           SUM(ROUND((VALOR_SERVICOS - VALOR_DEDUCOES) * ALIQUOTA, 2))
               AS ISS_RECALCULADO
    FROM NFSE
    WHERE SITUACAO = 'N'
      AND ISS_RETIDO = 'N'
    GROUP BY PRESTADOR_ID, COMPETENCIA
)
SELECT p.INSCRICAO_MUNICIPAL,
       TO_CHAR(n.COMPETENCIA, 'YYYY-MM') AS MES,
       n.ISS_NOTAS,
       n.ISS_RECALCULADO,
       g.VALOR_ISS AS ISS_GUIA,
       g.VALOR_ISS - n.ISS_NOTAS AS DIF_GUIA_VS_NOTAS
FROM NOTAS n
JOIN CONTRIBUINTES p
  ON p.ID = n.PRESTADOR_ID
LEFT JOIN GUIAS g
  ON g.PRESTADOR_ID = n.PRESTADOR_ID
 AND g.COMPETENCIA = n.COMPETENCIA
WHERE g.VALOR_ISS IS NULL
   OR g.VALOR_ISS <> n.ISS_NOTAS
   OR g.VALOR_ISS <> n.ISS_RECALCULADO
ORDER BY n.COMPETENCIA, p.INSCRICAO_MUNICIPAL;


-- CH-01 | Evidências obtidas na base local de teste
-- Analise do caso da inscrição 10000001, competência 2026-09.
-- Foram identificadas 5 notas divergentes (NFSE.ID 16 a 20), cada uma com diferença de 0,01 entre ISS_RECALCULADO e VALOR_ISS.
-- Soma de VALOR_ISS das notas: 1028,81.
-- ISS_RECALCULADO e VALOR_ISS da guia: 1028,86.
-- Diferença guia - notas: +0,05.
--
-- Analise Global:
-- Na análise global foram encontrados 3 prestadores com divergência: 10000013 (2026-08: +0,01),
-- 10000001 (2026-09: +0,05) e 10000002 (2026-10: +0,02).
-- Diferença acumulada observada: +0,08.
--
-- Hipótese de causa: A PKG_GUIA recalcula o ISS a partir dos valores de serviços, deduções e alíquota e esses dados analisados 
-- mostram que a guia coincide com o recálculo, mas não com a soma de NFSE.VALOR_ISS.
-- Esses resultados descrevem a base sintética local e não comprovam por si só a data de início ou o impacto disto em produção.

