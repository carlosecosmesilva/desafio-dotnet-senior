using System;
using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NotaCarioca.Dados;
using Oracle.ManagedDataAccess.Client;

namespace NotaCarioca.Testes
{
    [TestClass]
    public class RpsRepositorioIntegrationTests
    {
        [TestMethod]
        [TestCategory("Integration")]
        public void Inserir_RpsComMesmoPrestadorSerieNumero_DeveSerRejeitado()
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

                    OracleHelper.ExecuteNonQuery(
                        conn,
                        tx,
                        "INSERT INTO CONTRIBUINTES " +
                        "(ID, INSCRICAO_MUNICIPAL, DOCUMENTO, REGIME, ATIVO) " +
                        "VALUES (:id, :inscricao, :documento, 'N', 'S')",
                        OracleHelper.P("id", OracleDbType.Int64, prestadorId),
                        OracleHelper.P("inscricao", OracleDbType.Varchar2, inscricao),
                        OracleHelper.P("documento", OracleDbType.Varchar2, "99000000000001"));

                    InserirRps(conn, tx, prestadorId, 900001, "CH02A");

                    OracleException erroDuplicidade = null;
                    try
                    {
                        InserirRps(conn, tx, prestadorId, 900001, "CH02A");
                    }
                    catch (OracleException ex)
                    {
                        erroDuplicidade = ex;
                    }

                    Assert.IsNotNull(
                        erroDuplicidade,
                        "O banco deve rejeitar RPS repetido para o mesmo prestador, série e número.");
                    Assert.AreEqual(1, erroDuplicidade.Number);
                    Assert.IsTrue(
                        RpsRepositorio.EhViolacaoChaveNegocio(erroDuplicidade),
                        "A violação deve identificar a restrição de unicidade da chave do RPS.");
                }
                finally
                {
                    tx.Rollback();
                }
            }
        }

        private static void InserirRps(
            OracleConnection conn,
            OracleTransaction tx,
            long prestadorId,
            long numero,
            string serie)
        {
            long rpsId = Convert.ToInt64(
                OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_RPS.NEXTVAL FROM DUAL"));

            OracleHelper.ExecuteNonQuery(
                conn,
                tx,
                "INSERT INTO RPS (ID, PRESTADOR_ID, NUMERO, SERIE) " +
                "VALUES (:id, :prestador, :numero, :serie)",
                OracleHelper.P("id", OracleDbType.Int64, rpsId),
                OracleHelper.P("prestador", OracleDbType.Int64, prestadorId),
                OracleHelper.P("numero", OracleDbType.Int64, numero),
                OracleHelper.P("serie", OracleDbType.Varchar2, serie));
        }
    }
}
