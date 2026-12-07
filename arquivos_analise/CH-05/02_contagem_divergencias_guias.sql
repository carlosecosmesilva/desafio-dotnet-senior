-- Resumo das guias abertas em competencias com notas canceladas nao retidas.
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
           ) AS qtd_notas_canceladas
      FROM nfse
     GROUP BY prestador_id, TRUNC(competencia, 'MM')
),
base AS (
    SELECT g.prestador_id,
           g.competencia,
           NVL(g.valor_iss, 0) AS valor_guia,
           NVL(t.valor_notas_elegiveis, 0) AS valor_notas_elegiveis,
           NVL(t.valor_notas_canceladas, 0) AS valor_notas_canceladas,
           NVL(t.qtd_notas_canceladas, 0) AS qtd_notas_canceladas
      FROM guias g
      JOIN totais t
        ON t.prestador_id = g.prestador_id
       AND t.competencia = TRUNC(g.competencia, 'MM')
     WHERE g.situacao = 'A'
       AND t.qtd_notas_canceladas > 0
)
SELECT COUNT(*) AS qtd_guias_abertas_com_notas_canceladas,
       SUM(
           CASE
               WHEN ROUND(valor_guia, 2) <> ROUND(valor_notas_elegiveis, 2)
               THEN 1
               ELSE 0
           END
       ) AS qtd_guias_diferentes_do_total_elegivel,
       SUM(
           CASE
               WHEN valor_guia > valor_notas_elegiveis
               THEN valor_guia - valor_notas_elegiveis
               ELSE 0
           END
       ) AS excesso_total_candidato,
       SUM(
           CASE
               WHEN valor_notas_canceladas > 0
               THEN 1
               ELSE 0
           END
       ) AS qtd_competencias_com_iss_cancelado_positivo,
       SUM(
           CASE
               WHEN valor_notas_canceladas > 0
                AND ROUND(valor_guia, 2) =
                    ROUND(valor_notas_elegiveis + valor_notas_canceladas, 2)
               THEN 1
               ELSE 0
           END
       ) AS qtd_guias_iguais_a_elegiveis_mais_canceladas
  FROM base;

-- Detalha somente as guias abertas cujo valor difere da soma elegivel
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
           ) AS qtd_notas_canceladas
      FROM nfse
     GROUP BY prestador_id, TRUNC(competencia, 'MM')
)
SELECT g.prestador_id,
       g.competencia,
       g.situacao AS situacao_guia,
       g.valor_iss AS valor_guia,
       NVL(t.valor_notas_elegiveis, 0) AS valor_notas_elegiveis,
       NVL(t.valor_notas_canceladas, 0) AS valor_notas_canceladas,
       NVL(t.qtd_notas_canceladas, 0) AS qtd_notas_canceladas,
       NVL(g.valor_iss, 0) - NVL(t.valor_notas_elegiveis, 0) AS diferenca_guia_menos_elegiveis,
       CASE
           WHEN NVL(t.valor_notas_canceladas, 0) > 0
            AND ROUND(NVL(g.valor_iss, 0), 2) =
                ROUND(NVL(t.valor_notas_elegiveis, 0) +
                      NVL(t.valor_notas_canceladas, 0), 2)
           THEN 'GUIA INCLUI EXATAMENTE O ISS CANCELADO'
           ELSE 'DIVERGENCIA A INVESTIGAR'
       END AS indicacao
  FROM guias g
  JOIN totais t
    ON t.prestador_id = g.prestador_id
   AND t.competencia = TRUNC(g.competencia, 'MM')
 WHERE g.situacao = 'A'
   AND t.qtd_notas_canceladas > 0
   AND ROUND(NVL(g.valor_iss, 0), 2) <>
       ROUND(NVL(t.valor_notas_elegiveis, 0), 2)
 ORDER BY g.competencia, g.prestador_id;
