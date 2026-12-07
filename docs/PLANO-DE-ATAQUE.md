# Plano de ataque

As correções priorizaram a integridade fiscal: cálculo das guias (CH-01), unicidade do RPS e numeração das NFS-e (CH-02), e consistência entre cancelamento e guia (CH-05).

O suporte a CNPJs alfanuméricos era essencial, pois desde julho de 2026 a Receita Federal pode emitir documentos nesse formato (IN RFB nº 2.229/2024), ou seja, a implementação atual cobre validação, lotes, consultas e cancelamento, preservando os CNPJs numéricos, e a migration 005 adiciona armazenamento textual para o RPS.

## Próximas análises

- **CH-03 — Lotes grandes:** reproduzir um lote de 50 mil RPS e medir memória e tempo; identificar os principais pontos de alocação antes de propor mudanças, além disso, validar que o processamento mantém o lote completo sem aumentar o consumo de memória proporcionalmente ao volume.
- **CH-04 — Consultas lentas:** reproduzir a consulta de serviços tomados, coletar plano de execução e métricas, só então avaliar índices ou ajustes na consulta e medir novamente.

As correções e os testes foram validados na réplica local e na CI, portanto, antes da publicação, validar as migrations em Oracle 19c, com revisão do DBA é essencial.
