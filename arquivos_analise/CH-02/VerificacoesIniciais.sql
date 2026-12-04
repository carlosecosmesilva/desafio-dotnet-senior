-- Verificacoes iniciais antes da primeira reproducao.
-- Prestador usado no ambiente local: inscricao municipal 10000025.
-- Resultado observado: ID = 25.
SELECT ID
FROM CONTRIBUINTES
WHERE INSCRICAO_MUNICIPAL = '10000025';

-- Confirmado que a chave de negocio do RPS de teste ainda nao existe.
-- Chave escolhida para a primeira reproducao: prestador 10000025, serie CH02A, numero RPS 900001. 
-- Antes do envio, o resultado precisa ser 0 se o valor for maior que 0, a chave ja esta ocupada, então não é para enviar esse RPS novamente.
-- Resultado historico antes do envio: 0. 
-- Resultado ao reexecutar depois do teste: 1, pois o RPS foi emitido, esse sendo o estado esperado apos a reproducao.
SELECT COUNT(*) AS QTDE_RPS_DUPLICAVEL
FROM RPS
WHERE PRESTADOR_ID = (
    SELECT ID FROM CONTRIBUINTES
    WHERE INSCRICAO_MUNICIPAL = '10000025'
)
AND SERIE = 'CH02A'
AND NUMERO = 900001;

-- Confirmando que ainda nao existe NFS-e associada ao RPS de teste.
-- Antes do envio, o resultado precisa ser 0. 
-- Resultado historico antes do envio: 0. Ao executar apos o teste, o resultado deve ser 1 porque uma NFS-e foi emitida para o RPS vencedor.
SELECT COUNT(*) AS QTDE_NFSE
FROM NFSE n
JOIN RPS r ON r.NFSE_ID = n.ID
WHERE r.PRESTADOR_ID = (
    SELECT ID FROM CONTRIBUINTES
    WHERE INSCRICAO_MUNICIPAL = '10000025'
)
AND r.SERIE = 'CH02A'
AND r.NUMERO = 900001;

-- Analisando a situação da quantidade de RPS e erros dos lotes 9901, depois de enviar duas vezes o mesmo XML em paralelo.
-- Temos as seguintes possibilidades de situacao: 1=pendente, 2=processando, 3=concluido com erros, 4=concluido sem erros.
-- O resultado observado nos protocolos NC20261200001000 e NC20261200001001 respectivamente:
-- 1 - O lote terminou com E999/ORA-00001 em UK_NFSE_NUMERO (numero 9).
-- 2 - O outro concluiu sem erro.
SELECT PROTOCOLO, SITUACAO, QTD_RPS,
       DT_RECEBIMENTO, DT_PROCESSAMENTO, ERROS
FROM LOTES_RPS
WHERE NUMERO_LOTE = 9901
ORDER BY DT_RECEBIMENTO;

-- Após a analise a interpretação inicial foi que a restricao de unicidade de NFSE impediu a duplicidade do numero fiscal, mas a aplicacao respondeu E999 ao lote concorrente. 
-- A causa foi investigada nas consultas de VerificacoesDuranteAnalise.sql.