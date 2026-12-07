using System;
using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NotaCarioca.Dados;
using Oracle.ManagedDataAccess.Client;

namespace NotaCarioca.Testes
{
    [TestClass]
    public class GuiaRepositorioIntegrationTests
    {
        [TestMethod]
        [TestCategory("Integration")]
        public void RecalcularGuia_SomaIssArmazenadoNasNotasElegiveis()
        {
            using (OracleConnection conn = OracleHelper.AbrirConexao())
            using (OracleTransaction tx = conn.BeginTransaction())
            {
                try
                {
                    long prestadorId = Convert.ToInt64(
                        OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_CONTRIBUINTES.NEXTVAL FROM DUAL"));
                    string inscricao = "9" +
                        (prestadorId % 10000000).ToString("D7", CultureInfo.InvariantCulture);
                    DateTime competencia = new DateTime(2026, 9, 1);

                    InserirPrestador(conn, tx, prestadorId, inscricao);

                    InserirNfse(conn, tx, prestadorId, 1, competencia, 10.50m, 0.05m, 0.52m, "N", "N");
                    InserirNfse(conn, tx, prestadorId, 2, competencia, 100m, 0.05m, 5m, "N", "S");
                    InserirNfse(conn, tx, prestadorId, 3, competencia, 100m, 0.05m, 4m, "C", "N");
                    InserirNfse(conn, tx, prestadorId, 4, competencia, 100m, 0.05m, 3m, "S", "N");

                    using (OracleCommand cmd = OracleHelper.CriarProcedure(
                        conn, tx, "PKG_GUIA.RECALCULAR_GUIA"))
                    {
                        cmd.Parameters.Add(OracleHelper.P(
                            "p_prestador_id", OracleDbType.Int64, prestadorId));
                        cmd.Parameters.Add(OracleHelper.P(
                            "p_competencia", OracleDbType.Date, competencia));
                        cmd.ExecuteNonQuery();
                    }

                    decimal issNotas = Convert.ToDecimal(OracleHelper.ExecuteScalar(
                        conn,
                        tx,
                        "SELECT SUM(VALOR_ISS) FROM NFSE " +
                        "WHERE PRESTADOR_ID = :prestador " +
                        "AND COMPETENCIA = :competencia " +
                        "AND SITUACAO = 'N' AND ISS_RETIDO = 'N'",
                        OracleHelper.P("prestador", OracleDbType.Int64, prestadorId),
                        OracleHelper.P("competencia", OracleDbType.Date, competencia)));

                    object guia = OracleHelper.ExecuteScalar(
                        conn,
                        tx,
                        "SELECT VALOR_ISS FROM GUIAS " +
                        "WHERE PRESTADOR_ID = :prestador AND COMPETENCIA = :competencia",
                        OracleHelper.P("prestador", OracleDbType.Int64, prestadorId),
                        OracleHelper.P("competencia", OracleDbType.Date, competencia));

                    Assert.AreEqual(0.52m, issNotas);
                    Assert.IsNotNull(guia, "A rotina deveria criar a guia da competência.");
                    Assert.AreEqual(
                        issNotas,
                        Convert.ToDecimal(guia),
                        "A guia deve somar o ISS armazenado nas NFS-e elegíveis.");
                }
                finally
                {
                    tx.Rollback();
                }
            }
        }

        [TestMethod]
        [TestCategory("Integration")]
        public void CancelarNfse_RecalculaGuiaNaMesmaTransacao()
        {
            long prestadorId = 0;
            DateTime competencia = DateTime.MinValue;

            try
            {
                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    prestadorId = CriarPrestador(conn, tx);
                    competencia = CompetenciaAtual(conn, tx);
                    InserirNfse(conn, tx, prestadorId, 1, competencia, 100m, 0.05m, 5m, "N", "N");
                    RecalcularGuia(conn, tx, prestadorId, competencia);
                    tx.Commit();
                }

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    string erro = CancelarNfse(conn, tx, prestadorId, 1);
                    Assert.IsNull(erro, "O cancelamento deveria ser permitido.");
                    Assert.AreEqual("C", ObterSituacaoNfse(conn, tx, prestadorId, 1));
                    Assert.AreEqual(
                        0m,
                        ObterValorGuia(conn, tx, prestadorId, competencia),
                        "A guia deve refletir o cancelamento antes do commit.");
                    tx.Commit();
                }

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                {
                    Assert.AreEqual("C", ObterSituacaoNfse(conn, null, prestadorId, 1));
                    Assert.AreEqual(0m, ObterValorGuia(conn, null, prestadorId, competencia));
                }
            }
            finally
            {
                RemoverDadosDeTeste(prestadorId);
            }
        }

        [TestMethod]
        [TestCategory("Integration")]
        public void CancelarNfse_RollbackDesfazSituacaoERecalculoDaGuia()
        {
            long prestadorId = 0;
            DateTime competencia = DateTime.MinValue;

            try
            {
                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    prestadorId = CriarPrestador(conn, tx);
                    competencia = CompetenciaAtual(conn, tx);
                    InserirNfse(conn, tx, prestadorId, 1, competencia, 100m, 0.05m, 5m, "N", "N");
                    RecalcularGuia(conn, tx, prestadorId, competencia);
                    tx.Commit();
                }

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    string erro = CancelarNfse(conn, tx, prestadorId, 1);
                    Assert.IsNull(erro, "O cancelamento deveria ser permitido.");
                    Assert.AreEqual(
                        0m,
                        ObterValorGuia(conn, tx, prestadorId, competencia),
                        "O recálculo deve ocorrer dentro da transação do cancelamento.");
                    tx.Rollback();
                }

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                {
                    Assert.AreEqual(
                        "N",
                        ObterSituacaoNfse(conn, null, prestadorId, 1),
                        "O rollback deve restaurar a situação original da NFS-e.");
                    Assert.AreEqual(
                        5m,
                        ObterValorGuia(conn, null, prestadorId, competencia),
                        "O rollback deve restaurar o valor original da guia.");
                }
            }
            finally
            {
                RemoverDadosDeTeste(prestadorId);
            }
        }

        [TestMethod]
        [TestCategory("Integration")]
        public void AtualizarSituacaoEmMassa_RecalculaUmaGuiaPorPrestadorECompetencia()
        {
            long prestadorA = 0;
            long prestadorB = 0;

            try
            {
                DateTime competenciaAtual;
                DateTime competenciaAnterior;

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    competenciaAtual = CompetenciaAtual(conn, tx);
                    competenciaAnterior = competenciaAtual.AddMonths(-1);
                    prestadorA = CriarPrestador(conn, tx);
                    prestadorB = CriarPrestador(conn, tx);

                    InserirNfse(conn, tx, prestadorA, 1, competenciaAtual, 100m, 0.05m, 5m, "N", "N");
                    InserirNfse(conn, tx, prestadorA, 2, competenciaAtual, 140m, 0.05m, 7m, "N", "N");
                    InserirNfse(conn, tx, prestadorA, 3, competenciaAtual, 40m, 0.05m, 2m, "N", "N");
                    InserirNfse(conn, tx, prestadorA, 4, competenciaAnterior, 60m, 0.05m, 3m, "N", "N");
                    InserirNfse(conn, tx, prestadorA, 5, competenciaAnterior, 80m, 0.05m, 4m, "N", "N");
                    InserirNfse(conn, tx, prestadorB, 1, competenciaAtual, 180m, 0.05m, 9m, "N", "N");

                    RecalcularGuia(conn, tx, prestadorA, competenciaAtual);
                    RecalcularGuia(conn, tx, prestadorA, competenciaAnterior);
                    RecalcularGuia(conn, tx, prestadorB, competenciaAtual);
                    tx.Commit();
                }

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    int atualizadas = OracleHelper.ExecuteNonQuery(
                        conn,
                        tx,
                        "UPDATE NFSE SET SITUACAO = 'C' " +
                        "WHERE (PRESTADOR_ID = :prestadorA AND NUMERO IN (1, 2, 4)) " +
                        "OR (PRESTADOR_ID = :prestadorB AND NUMERO = 1)",
                        OracleHelper.P("prestadorA", OracleDbType.Int64, prestadorA),
                        OracleHelper.P("prestadorB", OracleDbType.Int64, prestadorB));

                    Assert.AreEqual(4, atualizadas);
                    Assert.AreEqual(2m, ObterValorGuia(conn, tx, prestadorA, competenciaAtual));
                    Assert.AreEqual(4m, ObterValorGuia(conn, tx, prestadorA, competenciaAnterior));
                    Assert.AreEqual(0m, ObterValorGuia(conn, tx, prestadorB, competenciaAtual));
                    tx.Commit();
                }

                using (OracleConnection conn = OracleHelper.AbrirConexao())
                {
                    Assert.AreEqual(2m, ObterValorGuia(conn, null, prestadorA, competenciaAtual));
                    Assert.AreEqual(4m, ObterValorGuia(conn, null, prestadorA, competenciaAnterior));
                    Assert.AreEqual(0m, ObterValorGuia(conn, null, prestadorB, competenciaAtual));
                }
            }
            finally
            {
                RemoverDadosDeTeste(prestadorA, prestadorB);
            }
        }

        private static long CriarPrestador(OracleConnection conn, OracleTransaction tx)
        {
            long prestadorId = Convert.ToInt64(
                OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_CONTRIBUINTES.NEXTVAL FROM DUAL"));
            string inscricao = "9" +
                (prestadorId % 10000000).ToString("D7", CultureInfo.InvariantCulture);

            InserirPrestador(conn, tx, prestadorId, inscricao);
            return prestadorId;
        }

        private static DateTime CompetenciaAtual(OracleConnection conn, OracleTransaction tx)
        {
            return Convert.ToDateTime(
                OracleHelper.ExecuteScalar(conn, tx, "SELECT TRUNC(SYSDATE, 'MM') FROM DUAL"));
        }

        private static void RecalcularGuia(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            DateTime competencia)
        {
            using (OracleCommand cmd = OracleHelper.CriarProcedure(conn, tx, "PKG_GUIA.RECALCULAR_GUIA"))
            {
                cmd.Parameters.Add(OracleHelper.P("p_prestador_id", OracleDbType.Int64, prestadorId));
                cmd.Parameters.Add(OracleHelper.P("p_competencia", OracleDbType.Date, competencia));
                cmd.ExecuteNonQuery();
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
                cmd.Parameters.Add(OracleHelper.P("p_motivo", OracleDbType.Varchar2, "Teste CH-05"));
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

        private static string ObterSituacaoNfse(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            long numero)
        {
            object situacao = OracleHelper.ExecuteScalar(
                conn,
                tx,
                "SELECT SITUACAO FROM NFSE WHERE PRESTADOR_ID = :prestador AND NUMERO = :numero",
                OracleHelper.P("prestador", OracleDbType.Int64, prestadorId),
                OracleHelper.P("numero", OracleDbType.Int64, numero));
            return Convert.ToString(situacao);
        }

        private static decimal ObterValorGuia(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            DateTime competencia)
        {
            object valor = OracleHelper.ExecuteScalar(
                conn,
                tx,
                "SELECT VALOR_ISS FROM GUIAS WHERE PRESTADOR_ID = :prestador AND COMPETENCIA = :competencia",
                OracleHelper.P("prestador", OracleDbType.Int64, prestadorId),
                OracleHelper.P("competencia", OracleDbType.Date, competencia));

            Assert.IsNotNull(valor, "A guia da competência deveria existir.");
            return Convert.ToDecimal(valor);
        }

        private static void RemoverDadosDeTeste(params long[] prestadoresId)
        {
            using (OracleConnection conn = OracleHelper.AbrirConexao())
            using (OracleTransaction tx = conn.BeginTransaction())
            {
                foreach (long prestadorId in prestadoresId)
                {
                    if (prestadorId <= 0) continue;

                    OracleHelper.ExecuteNonQuery(
                        conn, tx, "DELETE FROM GUIAS WHERE PRESTADOR_ID = :prestador",
                        OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                    OracleHelper.ExecuteNonQuery(
                        conn, tx, "DELETE FROM NFSE WHERE PRESTADOR_ID = :prestador",
                        OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                    OracleHelper.ExecuteNonQuery(
                        conn, tx, "DELETE FROM CONTRIBUINTES WHERE ID = :prestador",
                        OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                }
                tx.Commit();
            }
        }

        private static void InserirPrestador(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            string inscricao)
        {
            OracleHelper.ExecuteNonQuery(
                conn,
                tx,
                "INSERT INTO CONTRIBUINTES " +
                "(ID, INSCRICAO_MUNICIPAL, DOCUMENTO, REGIME, ATIVO) " +
                "VALUES (:id, :inscricao, :documento, 'N', 'S')",
                OracleHelper.P("id", OracleDbType.Int64, prestadorId),
                OracleHelper.P("inscricao", OracleDbType.Varchar2, inscricao),
                OracleHelper.P("documento", OracleDbType.Varchar2, "99000000000001"));
        }

        private static void InserirNfse(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            int numero,
            DateTime competencia,
            decimal valorServicos,
            decimal aliquota,
            decimal valorIss,
            string situacao,
            string issRetido)
        {
            long nfseId = Convert.ToInt64(
                OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_NFSE.NEXTVAL FROM DUAL"));

            OracleHelper.ExecuteNonQuery(
                conn,
                tx,
                "INSERT INTO NFSE " +
                "(ID, PRESTADOR_ID, NUMERO, DT_EMISSAO, COMPETENCIA, " +
                "VALOR_SERVICOS, VALOR_DEDUCOES, BASE_CALCULO, ALIQUOTA, " +
                "VALOR_ISS, ISS_RETIDO, SITUACAO) " +
                "VALUES (:id, :prestador, :numero, :emissao, :competencia, " +
                ":servicos, 0, :base, :aliquota, :iss, :retido, :situacao)",
                OracleHelper.P("id", OracleDbType.Int64, nfseId),
                OracleHelper.P("prestador", OracleDbType.Int64, prestadorId),
                OracleHelper.P("numero", OracleDbType.Int32, numero),
                OracleHelper.P("emissao", OracleDbType.Date, competencia.AddDays(1)),
                OracleHelper.P("competencia", OracleDbType.Date, competencia),
                OracleHelper.P("servicos", OracleDbType.Decimal, valorServicos),
                OracleHelper.P("base", OracleDbType.Decimal, valorServicos),
                OracleHelper.P("aliquota", OracleDbType.Decimal, aliquota),
                OracleHelper.P("iss", OracleDbType.Decimal, valorIss),
                OracleHelper.P("retido", OracleDbType.Char, issRetido),
                OracleHelper.P("situacao", OracleDbType.Char, situacao));
        }
    }
}
