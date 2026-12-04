Dando uma analisada no diff da **PR #118**, infelizmente **ainda não dá para aprovar nem subir na release de fechamento**, pois tem alguns pontos críticos de concorrência e regra fiscal que precisam de ajuste antes do merge.

Seguem os pontos que travam a PR:

### 1. Numeração fiscal com `SEQUENCE` global

- O problema é que a`SEQ_NFSE_NUMERO` é global, mas a numeração da NFS-e precisa ser sequencial por **prestador** e sem buracos e além disso, a `SEQUENCE` não sofre rollback em caso de erro (e o `CACHE 100` queima números se o banco reiniciar), gerando lacunas fiscais.
- Para resolver precisa voltar para uma alocação transacional controlada por prestador, e durante esse processo aproveitar para revisar a migration, pois o `MAX(NUMERO)` sem filtro por prestador vai varrer a tabela inteira em produção.

### 2. Race condition na emissão do mesmo RPS

- O problema é que validar `_rps.Existe` no código antes do `INSERT` não é atômico e como `IX_RPS_PRESTADOR_NUM` não é `UNIQUE`, as duas requisições simultâneas conseguem passar pela validação e emitir duas notas diferentes para o mesmo RPS.
- Então para resolver, o ideal é crar uma `UNIQUE CONSTRAINT` no banco para `(PRESTADOR_ID, SERIE, NUMERO)` e tratar a exceção de violação retornando o erro `E060`.

### 3. Lista `_resultados` compartilhada entre lotes

- Analisando o problema, verifica-se que colocar `lock` só no `.Add()` não resolve a concorrência, porque como a lista continua estática/compartilhada, um lote pode dar `.Clear()` ou ler os dados que outro lote acabou de processar, misturando retornos.
- Então para resolver tem que eliminar essa lista compartilhada e instanciar uma lista local dentro do escopo de cada lote.

### 4. Arredondamento divergindo do Oracle

- O problema é que a conversão para `Double` antes do arredondamento continua gerando imprecisão de ponto flutuante e até analisando o próprio caso do teste (`1234,50 * 0,03`), o .NET está dando `37,03`, enquanto o `ROUND` do Oracle retorna `37,04`, ou seja, o teste unitário novo acabou validando o valor errado.
- Então para resolver é necessário que se faça toda a conta usando `decimal` e ajustar os testes para baterem exato com o cálculo fiscal do Oracle (`37,04`).

### 5. Retry genérico para `ORA-00001`

- Com relação ao retry genérico para `ORA-00001`, capturar `ex.Number == 1` e tentar de novo para qualquer caso mascara os erros de negócio e acaba devolvendo um `E999` genérico no final, além de queimar números na sequence.
- Então a solução é inspecionar o nome da constraint na mensagem de erro, e só fazer o retry se for uma colisão realmente transitória e garanta que o rollback foi feito antes de tentar novamente.

### 6. Ordem de compilação no `init.sh`

- O problema é que o `03_pkg_nfse.sql` está sendo compilado antes da migration `V001` criar a sequence, o que deixa a package inválida na inicialização.
- Então temos que garantir a ordem correta de criação dos objetos e adicionar uma validação no final do script para checar se `PKG_NFSE` ficou `VALID`.

---

### O que falta para aprovar a PR

- Validar a performance, pois foi forçado o hint `INDEX(n IX_NFSE_TOMADOR_DT)`, mas como a query usa `TRUNC(DT_EMISSAO)`, o índice pode não estar sendo aproveitado como esperado, então precisamos do plano de execução e métricas reais no Oracle 19c para validar se houve ganho.
- Já na questão de testes de integração, ao analisar o teste manual de carga não pega colisão de sessão, ou seja, precisamos de testes automatizados no Oracle cobrindo concorrência de RPS, rollback de numeração e lotes simultâneos.
