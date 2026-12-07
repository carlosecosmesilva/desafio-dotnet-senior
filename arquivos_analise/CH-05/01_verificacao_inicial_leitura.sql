-- Verifica para confirmar a existencia e o estado dos objetos envolvidos.
SELECT object_name,
       object_type,
       status,
       last_ddl_time
  FROM user_objects
 WHERE object_name IN (
       'TRG_NFSE_SITUACAO_GUIA',
       'PKG_GUIA',
       'PKG_NFSE'
 )
 ORDER BY object_name, object_type;

-- Verifica o codigo atualmente instalado do trigger e dos packages.
SELECT name,
       type,
       line,
       text
  FROM user_source
 WHERE name IN (
       'TRG_NFSE_SITUACAO_GUIA',
       'PKG_GUIA',
       'PKG_NFSE'
 )
   AND type IN ('TRIGGER', 'PACKAGE', 'PACKAGE BODY')
 ORDER BY name, type, line;

-- Consultando as guias abertas em competencias que possuem notas canceladas nao retidas.
-- VALOR_NOTAS_ELEGIVEIS e o total esperado pela regra atual do PKG_GUIA.
-- VALOR_NOTAS_CANCELADAS ajuda a identificar se a guia ainda parece incluir notas canceladas. 
WITH totais AS (
    SELECT prestador_id,
           TRUNC(competencia, 'MM') AS competencia,
           SUM(
               CASE
                   WHEN situacao = 'N' AND iss_retido = 'N'
                   THEN NVL(valor_iss, 0)
                   ELSE 0
               END
           ) AS valor_notas_elegiveis,
           SUM(
               CASE
                   WHEN situacao = 'C' AND iss_retido = 'N'
                   THEN NVL(valor_iss, 0)
                   ELSE 0
               END
           ) AS valor_notas_canceladas,
           SUM(
               CASE
                   WHEN situacao = 'C' AND iss_retido = 'N'
                   THEN 1
                   ELSE 0
               END
           ) AS qtd_notas_canceladas_nao_retidas
      FROM nfse
     GROUP BY prestador_id, TRUNC(competencia, 'MM')
)
SELECT g.prestador_id,
       g.competencia,
       g.situacao AS situacao_guia,
       g.valor_iss AS valor_guia,
       NVL(t.valor_notas_elegiveis, 0) AS valor_notas_elegiveis,
       NVL(t.valor_notas_canceladas, 0) AS valor_notas_canceladas,
       NVL(t.qtd_notas_canceladas_nao_retidas, 0) AS qtd_notas_canceladas,
       CASE
           WHEN ROUND(NVL(g.valor_iss, 0), 2) =
                ROUND(NVL(t.valor_notas_elegiveis, 0) +
                      NVL(t.valor_notas_canceladas, 0), 2)
           THEN 'GUIA IGUAL A ELEGIVEIS + CANCELADAS'
           WHEN ROUND(NVL(g.valor_iss, 0), 2) =
                ROUND(NVL(t.valor_notas_elegiveis, 0), 2)
           THEN 'GUIA IGUAL A NOTAS ELEGIVEIS'
           ELSE 'OUTRA DIFERENCA - INVESTIGAR'
       END AS indicacao
  FROM guias g
  JOIN totais t
    ON t.prestador_id = g.prestador_id
   AND t.competencia = TRUNC(g.competencia, 'MM')
 WHERE g.situacao = 'A'
   AND t.qtd_notas_canceladas_nao_retidas > 0
 ORDER BY g.competencia, g.prestador_id;
