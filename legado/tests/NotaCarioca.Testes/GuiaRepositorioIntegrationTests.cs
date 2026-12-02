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
