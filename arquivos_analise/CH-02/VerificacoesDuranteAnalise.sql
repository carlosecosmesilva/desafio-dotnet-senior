-- Verificacoes complementares e resultados da analise

-- Inspeção dos dois protocolos da primeira reproducao concorrente do mesmo RPS (prestador 10000025, serie CH02A, numero 900001).
-- Ao analisar foi observado que:
-- NC20261200001000 terminou na situacao 3 e retornou E999/ORA-00001, apontando UK_NFSE_NUMERO para PRESTADOR_ID 25 e NUMERO 9.
-- NC20261200001001 terminou na situacao 4.
SELECT PROTOCOLO,
       SITUACAO,
       QTD_RPS,
       DBMS_LOB.SUBSTR(ERROS, 4000, 1) AS ERROS
FROM LOTES_RPS
WHERE PROTOCOLO IN (
    'NC20261200001000',
    'NC20261200001001'
)
ORDER BY PROTOCOLO;

-- Efetuando a confirmação de qual registro RPS permaneceu apos a disputa.
-- Durante o processo somente um RPS (ID 1002), permaneceu vinculado ao protocolo NC20261200001001, com NFSE_ID 2005255.
SELECT r.ID AS RPS_ID,
       r.PRESTADOR_ID,
       r.SERIE,
       r.NUMERO,
       r.PROTOCOLO,
       r.NFSE_ID
FROM RPS r
WHERE r.PRESTADOR_ID = (
    SELECT ID
    FROM CONTRIBUINTES
    WHERE INSCRICAO_MUNICIPAL = '10000025'
)
AND r.SERIE = 'CH02A'
AND r.NUMERO = 900001;

-- Confirmação se a NFS-e foi associada ao RPS vencedor.
-- Analisando foi identificado que somente uma NFS-e, numero fiscal 9, foi ligada ao RPS_ID 1002.
SELECT n.ID AS NFSE_ID,
       n.NUMERO AS NUMERO_NFSE,
       n.RPS_ID,
       r.PROTOCOLO
FROM NFSE n
JOIN RPS r ON r.ID = n.RPS_ID
WHERE r.PRESTADOR_ID = (
    SELECT ID
    FROM CONTRIBUINTES
    WHERE INSCRICAO_MUNICIPAL = '10000025'
)
AND r.SERIE = 'CH02A'
AND r.NUMERO = 900001;

-- Analisando duplicidades persistidas da chave de negocio do RPS em toda a tabela, verificando por prestador, serie e numero, durante o processo nenhuma linha foi retornada.
-- Porém, isso somente informa que nao foram encontradas duplicidades existentes, mas nao provaa que a aplicacao impeçam uma corrida futura.
SELECT PRESTADOR_ID, SERIE, NUMERO, COUNT(*) AS QUANTIDADE
FROM RPS
GROUP BY PRESTADOR_ID, SERIE, NUMERO
HAVING COUNT(*) > 1;

-- Procurado se havia mais de uma NFS-e associada ao mesmo RPS_ID e foi identificado que nenhuma linha retornou na consulta.
SELECT RPS_ID, COUNT(*) AS QUANTIDADE
FROM NFSE
WHERE RPS_ID IS NOT NULL
GROUP BY RPS_ID
HAVING COUNT(*) > 1;

-- Durante o processo foi inspecionado também as constraints efetivamente instaladas em RPS e na pre-migration, existiam PK_RPS, FK_RPS_PRESTADOR e constraints de verificacao, mas nao havia constraint UNIQUE para PRESTADOR_ID/SERIE/NUMERO.
-- Depois da migration local, se executar novamente deve mostrar tambem UK_RPS_PRESTADOR_SERIE_NUMERO e NN_RPS_SERIE habilitadas.
SELECT CONSTRAINT_NAME, CONSTRAINT_TYPE, STATUS
FROM USER_CONSTRAINTS
WHERE TABLE_NAME = 'RPS'
ORDER BY CONSTRAINT_NAME;

-- Ainda durante o processo foi inspecionado se o indice da chave de negocio era unico e na pre-migration, IX_RPS_PRESTADOR_NUM era NONUNIQUE nas tres colunas e PK_RPS era UNIQUE somente para ID. 
-- Obs: Como o Oracle pode manter o indice de suporte como NONUNIQUE; nao use este bloco sozinho para concluir se a constraint esta ativa
SELECT 
    ic.INDEX_NAME, 
    i.UNIQUENESS, 
    ic.COLUMN_NAME, 
    ic.COLUMN_POSITION
FROM USER_IND_COLUMNS ic
JOIN USER_INDEXES i 
    ON ic.INDEX_NAME = i.INDEX_NAME
WHERE ic.TABLE_NAME = 'RPS'
ORDER BY ic.INDEX_NAME, ic.COLUMN_POSITION;

-- Verificando se havia RPS sem serie antes de torna-la obrigatoria.
-- Durante a pre-migration foi 0, e na consulta atual tambem deve retornar 0, pois a migration passou a exigir SERIE.
SELECT COUNT(*) AS RPS_COM_SERIE_NULA
FROM RPS
WHERE SERIE IS NULL;

-- Revisando os lotes da segunda reproducao, com RPS distintos do mesmo prestador enviados simultaneamente (lotes 9910 e 9911).
-- Analisando foi identificado que o lote 9910 / protocolo NC20261200001005 estava na situacao 3, E999/ORA-00001, UK_NFSE_NUMERO, PRESTADOR_ID = 25 e NUMERO fiscal = 11.
-- Ja o lote 9911 ficou com o protocolo NC20261200001006 e situacao 4.
SELECT PROTOCOLO, NUMERO_LOTE, SITUACAO,
       DBMS_LOB.SUBSTR(ERROS, 2000, 1) AS ERROS
FROM LOTES_RPS
WHERE NUMERO_LOTE IN (9910, 9911)
ORDER BY NUMERO_LOTE;

-- Ultima verificação para identificar qual RPS recebeu o numero fiscal disputado.
-- Durante a analise o RPS CH02C/900011 foi associado a NFS-e 11, já o RPS CH02C/900010 não aparece como emitido, pois seu lote falhou.
-- A consulta e restrita ao prestador e aos dois RPS da reproducao.
SELECT n.PRESTADOR_ID, n.NUMERO AS NUMERO_NFSE,
       r.SERIE, r.NUMERO AS NUMERO_RPS, r.PROTOCOLO
FROM NFSE n
JOIN RPS r ON r.NFSE_ID = n.ID
WHERE n.PRESTADOR_ID = (
    SELECT ID FROM CONTRIBUINTES
    WHERE INSCRICAO_MUNICIPAL = '10000025'
)
AND r.SERIE = 'CH02C'
AND r.NUMERO IN (900010, 900011)
ORDER BY n.NUMERO;

-- Sendo assim, a reproducao confirma colisao no calculo concorrente MAX(NUMERO)+1 da PKG_NFSE.GERAR_NFSE. 
-- A UK_NFSE_NUMERO preservou a unicidade da NFSE, mas um processamento terminou em E999. 
-- Por fim, a sequence SEQ_NFSE nao e substituta direta porque o requisito fiscal exige numeracao sem lacunas.
--
-- Observação do que foi feito: Na migration local foi adicionado a unicidade para a chave do RPS e NOT NULL na serie.
-- Com isso, protegemos a identidade do RPS, mas nao corrigimos ainda a colisao de NUMERO da NFSE.