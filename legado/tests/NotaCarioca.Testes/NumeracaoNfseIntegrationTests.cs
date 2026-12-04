using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NotaCarioca.Dados;
using Oracle.ManagedDataAccess.Client;

namespace NotaCarioca.Testes
{
    [TestClass]
    public class NumeracaoNfseIntegrationTests
    {
        private const int EmissoesConcorrentes = 12;

        [TestMethod]
        [TestCategory("Integration")]
        public void GerarNfse_EmissoesConcorrentesDoMesmoPrestador_GeraNumerosConsecutivos()
        {
            long prestadorId = CriarPrestadorComRps(EmissoesConcorrentes, out long[] rpsIds);

            try
            {
                using (CountdownEvent prontos = new CountdownEvent(EmissoesConcorrentes))
                using (ManualResetEvent iniciar = new ManualResetEvent(false))
                {
                    List<Task<ResultadoEmissao>> tarefas = new List<Task<ResultadoEmissao>>();
                    for (int i = 0; i < EmissoesConcorrentes; i++)
                    {
                        long rpsId = rpsIds[i];
                        tarefas.Add(Task.Run(() => Emitir(prestadorId, rpsId, prontos, iniciar)));
                    }

                    Assert.IsTrue(
                        prontos.Wait(TimeSpan.FromSeconds(60)),
                        "Todas as sessoes Oracle devem estar prontas antes da largada.");
                    iniciar.Set();

                    Assert.IsTrue(
                        Task.WaitAll(tarefas.ToArray(), TimeSpan.FromSeconds(90)),
                        "Todas as emissoes concorrentes devem terminar.");

                    ResultadoEmissao[] resultados = tarefas.Select(t => t.Result).ToArray();
                    string falhas = string.Join(
                        Environment.NewLine,
                        resultados.Where(r => !r.Sucesso).Select(r => r.Erro));
                    Assert.IsTrue(
                        resultados.All(r => r.Sucesso),
                        "Nenhuma emissao deve falhar. Erros: " + falhas);

                    long[] numeros = resultados.Select(r => r.NumeroNfse).OrderBy(n => n).ToArray();
                    CollectionAssert.AreEqual(
                        Enumerable.Range(1, EmissoesConcorrentes).Select(n => (long)n).ToArray(),
                        numeros,
                        "Um prestador novo deve receber numeros sem duplicidade e sem lacunas.");
                }
            }
            finally
            {
                RemoverDadosDeTeste(prestadorId);
            }
        }

        [TestMethod]
        [TestCategory("Integration")]
        public void GerarNfse_RollbackNaoConsomeNumeroFiscal()
        {
            long prestadorId = CriarPrestadorComRps(2, out long[] rpsIds);

            try
            {
                long numeroDesfeito;
                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    numeroDesfeito = GerarNfse(conn, tx, prestadorId, rpsIds[0]);
                    tx.Rollback();
                }

                long numeroConfirmado;
                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    numeroConfirmado = GerarNfse(conn, tx, prestadorId, rpsIds[1]);
                    tx.Commit();
                }

                Assert.AreEqual(1L, numeroDesfeito);
                Assert.AreEqual(
                    numeroDesfeito,
                    numeroConfirmado,
                    "O numero fiscal de uma transacao desfeita deve poder ser atribuido novamente.");
            }
            finally
            {
                RemoverDadosDeTeste(prestadorId);
            }
        }

        [TestMethod]
        [TestCategory("Integration")]
        public void GerarNfse_CancelamentoNaoReutilizaNumeroFiscal()
        {
            long prestadorId = CriarPrestadorComRps(2, out long[] rpsIds);

            try
            {
                long numeroCancelado;
                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    numeroCancelado = GerarNfse(conn, tx, prestadorId, rpsIds[0]);
                    tx.Commit();
                }

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    string codigoErro = CancelarNfse(conn, tx, prestadorId, numeroCancelado);
                    tx.Commit();
                    Assert.IsNull(codigoErro, "A NFS-e de teste deveria ser cancelada.");
                }

                long proximoNumero;
                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    proximoNumero = GerarNfse(conn, tx, prestadorId, rpsIds[1]);
                    tx.Commit();
                }

                Assert.AreEqual(1L, numeroCancelado);
                Assert.AreEqual(
                    2L,
                    proximoNumero,
                    "O numero de uma NFS-e cancelada continua consumido e nao deve ser reutilizado.");
            }
            finally
            {
                RemoverDadosDeTeste(prestadorId);
            }
        }

        private static ResultadoEmissao Emitir(
            long prestadorId,
            long rpsId,
            CountdownEvent prontos,
            ManualResetEvent iniciar)
        {
            using (OracleConnection conn = OracleHelper.AbrirConexao())
            using (OracleTransaction tx = conn.BeginTransaction())
            {
                prontos.Signal();
                if (!iniciar.WaitOne(TimeSpan.FromSeconds(60)))
                    return ResultadoEmissao.Falha("Timeout esperando largada.");

                try
                {
                    long numero = GerarNfse(conn, tx, prestadorId, rpsId);
                    tx.Commit();
                    return ResultadoEmissao.SucessoComNumero(numero);
                }
                catch (OracleException ex)
                {
                    return ResultadoEmissao.Falha(
                        "Oracle " + ex.Number.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message);
                }
            }
        }

        private static string CancelarNfse(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            long numero)
        {
            using (OracleCommand cmd = OracleHelper.CriarProcedure(conn, tx, "PKG_NFSE.CANCELAR_NFSE"))
            {
                cmd.Parameters.Add(OracleHelper.P("p_prestador_id", OracleDbType.Int64, prestadorId));
                cmd.Parameters.Add(OracleHelper.P("p_numero", OracleDbType.Int64, numero));
                cmd.Parameters.Add(OracleHelper.P("p_motivo", OracleDbType.Varchar2, "Teste CH-02"));
                OracleParameter erro = new OracleParameter("o_codigo_erro", OracleDbType.Varchar2, 10);
                erro.Direction = System.Data.ParameterDirection.Output;
                cmd.Parameters.Add(erro);
                cmd.ExecuteNonQuery();

                if (erro.Value == null || erro.Value == DBNull.Value)
                    return null;

                string codigo = erro.Value.ToString();
                return codigo == "null" || codigo.Length == 0 ? null : codigo;
            }
        }

        private static long GerarNfse(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            long rpsId)
        {
            using (OracleCommand cmd = OracleHelper.CriarProcedure(conn, tx, "PKG_NFSE.GERAR_NFSE"))
            {
                cmd.Parameters.Add(OracleHelper.P("p_rps_id", OracleDbType.Int64, rpsId));
                cmd.Parameters.Add(OracleHelper.P("p_prestador_id", OracleDbType.Int64, prestadorId));
                DateTime competencia = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                cmd.Parameters.Add(OracleHelper.P("p_competencia", OracleDbType.Date, competencia));
                cmd.Parameters.Add(OracleHelper.P("p_item", OracleDbType.Varchar2, "13.02"));
                cmd.Parameters.Add(OracleHelper.P("p_discriminacao", OracleDbType.Varchar2, "Teste de integracao CH-02"));
                cmd.Parameters.Add(OracleHelper.P("p_valor_servicos", OracleDbType.Decimal, 100m));
                cmd.Parameters.Add(OracleHelper.P("p_valor_deducoes", OracleDbType.Decimal, 0m));
                cmd.Parameters.Add(OracleHelper.P("p_aliquota", OracleDbType.Decimal, 0.05m));
                cmd.Parameters.Add(OracleHelper.P("p_valor_iss", OracleDbType.Decimal, 5m));
                cmd.Parameters.Add(OracleHelper.P("p_iss_retido", OracleDbType.Varchar2, "N"));
                cmd.Parameters.Add(OracleHelper.P("p_tomador_doc", OracleDbType.Varchar2, "01234567000195"));
                cmd.Parameters.Add(OracleHelper.P("p_tomador_razao", OracleDbType.Varchar2, "Tomador de teste CH-02"));

                OracleParameter oId = new OracleParameter("o_nfse_id", OracleDbType.Int64);
                oId.Direction = System.Data.ParameterDirection.Output;
                OracleParameter oNumero = new OracleParameter("o_numero", OracleDbType.Int64);
                oNumero.Direction = System.Data.ParameterDirection.Output;
                OracleParameter oCodigo = new OracleParameter("o_codigo_verificacao", OracleDbType.Varchar2, 20);
                oCodigo.Direction = System.Data.ParameterDirection.Output;
                cmd.Parameters.Add(oId);
                cmd.Parameters.Add(oNumero);
                cmd.Parameters.Add(oCodigo);
                cmd.ExecuteNonQuery();

                return Convert.ToInt64(oNumero.Value.ToString(), CultureInfo.InvariantCulture);
            }
        }

        private static long CriarPrestadorComRps(int quantidade, out long[] rpsIds)
        {
            using (OracleConnection conn = OracleHelper.AbrirConexao())
            using (OracleTransaction tx = conn.BeginTransaction())
            {
                long prestadorId = Convert.ToInt64(
                    OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_CONTRIBUINTES.NEXTVAL FROM DUAL"));
                string inscricao = "9" +
                    (prestadorId % 10000000).ToString("D7", CultureInfo.InvariantCulture);

                OracleHelper.ExecuteNonQuery(
                    conn,
                    tx,
                    "INSERT INTO CONTRIBUINTES " +
                    "(ID, INSCRICAO_MUNICIPAL, DOCUMENTO, REGIME, ATIVO) " +
                    "VALUES (:id, :inscricao, :documento, 'N', 'S')",
                    OracleHelper.P("id", OracleDbType.Int64, prestadorId),
                    OracleHelper.P("inscricao", OracleDbType.Varchar2, inscricao),
                    OracleHelper.P("documento", OracleDbType.Varchar2, "99000000000001"));

                rpsIds = new long[quantidade];
                for (int i = 0; i < quantidade; i++)
                {
                    long rpsId = Convert.ToInt64(
                        OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_RPS.NEXTVAL FROM DUAL"));
                    rpsIds[i] = rpsId;
                    OracleHelper.ExecuteNonQuery(
                        conn,
                        tx,
                        "INSERT INTO RPS (ID, PRESTADOR_ID, NUMERO, SERIE) " +
                        "VALUES (:id, :prestador, :numero, :serie)",
                        OracleHelper.P("id", OracleDbType.Int64, rpsId),
                        OracleHelper.P("prestador", OracleDbType.Int64, prestadorId),
                        OracleHelper.P("numero", OracleDbType.Int64, 900000 + i),
                        OracleHelper.P("serie", OracleDbType.Varchar2, "TCH02"));
                }

                tx.Commit();
                return prestadorId;
            }
        }

        private static void RemoverDadosDeTeste(long prestadorId)
        {
            using (OracleConnection conn = OracleHelper.AbrirConexao())
            using (OracleTransaction tx = conn.BeginTransaction())
            {
                OracleHelper.ExecuteNonQuery(
                    conn,
                    tx,
                    "DELETE FROM GUIAS WHERE PRESTADOR_ID = :prestador",
                    OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                OracleHelper.ExecuteNonQuery(
                    conn,
                    tx,
                    "DELETE FROM NFSE WHERE PRESTADOR_ID = :prestador",
                    OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                OracleHelper.ExecuteNonQuery(
                    conn,
                    tx,
                    "DELETE FROM RPS WHERE PRESTADOR_ID = :prestador",
                    OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                OracleHelper.ExecuteNonQuery(
                    conn,
                    tx,
                    "DELETE FROM CONTRIBUINTES WHERE ID = :prestador",
                    OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                tx.Commit();
            }
        }

        private sealed class ResultadoEmissao
        {
            public bool Sucesso;
            public long NumeroNfse;
            public string Erro;

            public static ResultadoEmissao SucessoComNumero(long numero)
            {
                return new ResultadoEmissao { Sucesso = true, NumeroNfse = numero };
            }

            public static ResultadoEmissao Falha(string erro)
            {
                return new ResultadoEmissao { Sucesso = false, Erro = erro };
            }
        }
    }
}
