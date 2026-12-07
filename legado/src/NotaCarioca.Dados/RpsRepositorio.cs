using System;
using System.Data;
using NotaCarioca.Dominio;
using Oracle.ManagedDataAccess.Client;

namespace NotaCarioca.Dados
{
    public class RpsRepositorio
    {
        public const string ConstraintChaveNegocio = "UK_RPS_PRESTADOR_SERIE_NUMERO";

        public static bool EhViolacaoChaveNegocio(OracleException ex)
        {
            return ex != null &&
                   ex.Number == 1 &&
                   ex.Message.IndexOf(ConstraintChaveNegocio, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public bool Existe(OracleConnection conn, OracleTransaction tx, long prestadorId, string serie, long numero)
        {
            string sql = "SELECT COUNT(*) FROM RPS WHERE PRESTADOR_ID = :prest AND SERIE = :serie AND NUMERO = :num";
            object o = OracleHelper.ExecuteScalar(conn, tx, sql,
                OracleHelper.P("prest", prestadorId),
                OracleHelper.P("serie", serie),
                OracleHelper.P("num", numero));
            return Convert.ToInt32(o) > 0;
        }

        public long Inserir(OracleConnection conn, OracleTransaction tx, long prestadorId, long numero, string serie, int tipo,
                            DateTime dtEmissao, string protocolo, string tomadorDoc, string tomadorRazao)
        {
            long id = Convert.ToInt64(OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_RPS.NEXTVAL FROM DUAL"));

            string documento = ValidadorDocumento.NormalizarCpfOuCnpj(tomadorDoc);
            object cnpj = DBNull.Value;
            object cnpjTexto = DBNull.Value;
            object cpf = DBNull.Value;
            if (documento.Length == 14)
            {
                cnpjTexto = documento;
                if (ValidadorDocumento.SomenteDigitos(documento) == documento)
                    cnpj = ValidadorDocumento.ParaNumero(documento);
            }
            else if (documento.Length == 11)
            {
                cpf = ValidadorDocumento.ParaNumero(documento);
            }

            string sql = "INSERT INTO RPS (ID, PRESTADOR_ID, NUMERO, SERIE, TIPO, DT_EMISSAO, PROTOCOLO, " +
                         "TOMADOR_CNPJ, TOMADOR_CNPJ_TEXTO, TOMADOR_CPF, TOMADOR_RAZAO) " +
                         "VALUES (:id, :prest, :num, :serie, :tipo, :dt, :prot, :cnpj, :cnpjTexto, :cpf, :razao)";
            OracleHelper.ExecuteNonQuery(conn, tx, sql,
                OracleHelper.P("id", id),
                OracleHelper.P("prest", prestadorId),
                OracleHelper.P("num", numero),
                OracleHelper.P("serie", serie),
                OracleHelper.P("tipo", tipo),
                OracleHelper.P("dt", OracleDbType.Date, dtEmissao),
                OracleHelper.P("prot", protocolo),
                OracleHelper.P("cnpj", OracleDbType.Int64, cnpj),
                OracleHelper.P("cnpjTexto", OracleDbType.Varchar2, cnpjTexto),
                OracleHelper.P("cpf", OracleDbType.Int64, cpf),
                OracleHelper.P("razao", tomadorRazao));
            return id;
        }
    }
}
