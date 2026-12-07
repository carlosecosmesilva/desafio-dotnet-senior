-- Efetua validação do trigger verificando se esta habilitado no schema conectado.
SELECT trigger_name,
       status,
       triggering_event,
       trigger_type,
       table_name
  FROM user_triggers
 WHERE trigger_name = 'TRG_NFSE_SITUACAO_GUIA';