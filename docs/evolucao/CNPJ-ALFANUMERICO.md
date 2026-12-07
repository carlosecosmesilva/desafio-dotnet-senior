# CNPJ alfanumérico

O sistema aceita CNPJs de 14 posições: as 12 primeiras alfanuméricas e as duas últimas numéricas. A validação dos dígitos verificadores segue a regra oficial da Receita Federal.

O suporte cobre recepção e processamento de lotes, consultas e cancelamento. CNPJs são preservados como texto, enquanto os numéricos continuam compatíveis com o fluxo existente. A migration 005 adiciona armazenamento textual ao RPS sem alterar os registros históricos.

Testes unitários e de integração verificam o cálculo dos dígitos e o fluxo ponta a ponta.
