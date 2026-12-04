using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NotaCarioca.Dados;
using NotaCarioca.Servicos;
using Oracle.ManagedDataAccess.Client;

namespace NotaCarioca.Testes
{
    [TestClass]
    public class ProcessadorLoteRpsIntegrationTests
    {
        private const int QuantidadeLotes = 8;
        private const int RpsPorLote = 12;

        [TestMethod]
        [TestCategory("Integration")]
        public void ProcessarLotesConcorrentes_SalvaSomenteErrosDoProprioLote()
        {
            long prestadorId = CriarPrestador();
            List<string> protocolos = new List<string>();
            Dictionary<string, LoteEsperado> esperados = new Dictionary<string, LoteEsperado>();
            LoteRepositorio lotes = new LoteRepositorio();

            try
            {
                for (int i = 0; i < QuantidadeLotes; i++)
                {
                    string codigoErro = i % 2 == 0 ? "E020" : "E061";
                    long primeiroNumero = 700000 + (i * RpsPorLote);
                    string xml = CriarXmlLote(i + 1, primeiroNumero, codigoErro, RpsPorLote);
                    string protocolo = lotes.Inserir(prestadorId, i + 1, RpsPorLote, xml);

                    protocolos.Add(protocolo);
                    esperados.Add(protocolo, new LoteEsperado(codigoErro, primeiroNumero));
                }

                new ProcessadorLoteRps().ProcessarLotes(protocolos);

                foreach (KeyValuePair<string, LoteEsperado> esperado in esperados)
                {
                    DataTable resultado = OracleHelper.ExecuteDataTable(
                        "SELECT SITUACAO, DBMS_LOB.SUBSTR(ERROS, 4000, 1) AS ERROS " +
                        "FROM LOTES_RPS WHERE PROTOCOLO = :prot",
                        OracleHelper.P("prot", OracleDbType.Varchar2, esperado.Key));

                    Assert.AreEqual(1, resultado.Rows.Count, "O protocolo deve continuar registrado.");
                    DataRow lote = resultado.Rows[0];
                    Assert.AreEqual(3, Convert.ToInt32(lote["SITUACAO"]), "O lote deve terminar com erros.");

                    XmlDocument xmlErros = new XmlDocument();
                    xmlErros.LoadXml(Convert.ToString(lote["ERROS"]));
                    XmlNodeList mensagens = xmlErros.SelectNodes(
                        "/ListaMensagemRetorno/MensagemRetorno");

                    Assert.AreEqual(
                        RpsPorLote,
                        mensagens.Count,
                        "Cada lote deve conter exatamente os resultados de seus RPS.");

                    List<long> numeros = new List<long>();
                    foreach (XmlNode mensagem in mensagens)
                    {
                        Assert.AreEqual(esperado.Value.CodigoErro, mensagem.SelectSingleNode("Codigo").InnerText);
                        numeros.Add(Convert.ToInt64(
                            mensagem.SelectSingleNode("IdentificacaoRps/Numero").InnerText,
                            CultureInfo.InvariantCulture));
                    }

                    List<long> numerosEsperados = Enumerable.Range(0, RpsPorLote)
                        .Select(indice => esperado.Value.PrimeiroNumero + indice)
                        .ToList();
                    CollectionAssert.AreEquivalent(numerosEsperados, numeros);
                }
            }
            finally
            {
                RemoverDadosDeTeste(prestadorId);
            }
        }

        [TestMethod]
        [TestCategory("Integration")]
        public void ProcessarLotesConcorrentes_MesmoProtocolo_EProcessadoUmaUnicaVez()
        {
            long prestadorId = CriarPrestador();
            string protocolo = null;

            try
            {
                LoteRepositorio lotes = new LoteRepositorio();
                protocolo = lotes.Inserir(
                    prestadorId,
                    99,
                    1,
                    CriarXmlLote(99, 800001, null, 1));

                ProcessadorLoteRps processador = new ProcessadorLoteRps();
                using (CountdownEvent prontos = new CountdownEvent(2))
                using (ManualResetEvent iniciar = new ManualResetEvent(false))
                {
                    Task[] tarefas = Enumerable.Range(0, 2)
                        .Select(_ => Task.Run(() =>
                        {
                            prontos.Signal();
                            if (!iniciar.WaitOne(TimeSpan.FromSeconds(30)))
                                throw new TimeoutException("Timeout aguardando o inicio concorrente.");

                            processador.ProcessarLotes(new List<string> { protocolo });
                        }))
                        .ToArray();

                    Assert.IsTrue(
                        prontos.Wait(TimeSpan.FromSeconds(30)),
                        "As duas chamadas devem estar prontas antes da largada.");
                    iniciar.Set();
                    Assert.IsTrue(
                        Task.WaitAll(tarefas, TimeSpan.FromSeconds(90)),
                        "As duas tentativas de processamento devem terminar.");
                }

                DataTable lote = OracleHelper.ExecuteDataTable(
                    "SELECT SITUACAO FROM LOTES_RPS WHERE PROTOCOLO = :prot",
                    OracleHelper.P("prot", OracleDbType.Varchar2, protocolo));
                Assert.AreEqual(1, lote.Rows.Count);
                Assert.AreEqual(4, Convert.ToInt32(lote.Rows[0]["SITUACAO"]));

                object quantidadeNfse = OracleHelper.ExecuteScalar(
                    "SELECT COUNT(*) FROM NFSE WHERE PRESTADOR_ID = :prestador",
                    OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                Assert.AreEqual(
                    1,
                    Convert.ToInt32(quantidadeNfse),
                    "As tentativas concorrentes devem produzir uma unica NFS-e.");

                object quantidadeRps = OracleHelper.ExecuteScalar(
                    "SELECT COUNT(*) FROM RPS WHERE PRESTADOR_ID = :prestador",
                    OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
                Assert.AreEqual(1, Convert.ToInt32(quantidadeRps));
            }
            finally
            {
                RemoverDadosDeTeste(prestadorId);
            }
        }

        private static long CriarPrestador()
        {
            using (OracleConnection conn = OracleHelper.AbrirConexao())
            using (OracleTransaction tx = conn.BeginTransaction())
            {
                long prestadorId = Convert.ToInt64(
                    OracleHelper.ExecuteScalar(conn, tx, "SELECT SEQ_CONTRIBUINTES.NEXTVAL FROM DUAL"));
                string inscricao = "9" +
                    (prestadorId % 10000000).ToString("D7", CultureInfo.InvariantCulture);
                string documento = prestadorId.ToString("D14", CultureInfo.InvariantCulture);

                OracleHelper.ExecuteNonQuery(
                    conn,
                    tx,
                    "INSERT INTO CONTRIBUINTES " +
                    "(ID, INSCRICAO_MUNICIPAL, DOCUMENTO, REGIME, ATIVO) " +
                    "VALUES (:id, :inscricao, :documento, 'N', 'S')",
                    OracleHelper.P("id", OracleDbType.Int64, prestadorId),
                    OracleHelper.P("inscricao", OracleDbType.Varchar2, inscricao),
                    OracleHelper.P("documento", OracleDbType.Varchar2, documento));

                tx.Commit();
                return prestadorId;
            }
        }

        private static string CriarXmlLote(
            long numeroLote,
            long primeiroNumero,
            string codigoErro,
            int quantidadeRps)
        {
            StringBuilder xml = new StringBuilder();
            xml.Append("<EnviarLoteRpsEnvio><LoteRps><NumeroLote>")
                .Append(numeroLote.ToString(CultureInfo.InvariantCulture))
                .Append("</NumeroLote><Prestador><InscricaoMunicipal>10000001</InscricaoMunicipal>")
                .Append("</Prestador><QuantidadeRps>").Append(quantidadeRps)
                .Append("</QuantidadeRps><ListaRps>");

            for (int i = 0; i < quantidadeRps; i++)
            {
                long numero = primeiroNumero + i;
                string documento = codigoErro == "E020" ? "11111111111111" : "11222333000181";
                string itemServico = codigoErro == "E061" ? "INVALIDO" : "13.02";

                xml.Append("<Rps><InfRps><IdentificacaoRps><Numero>")
                    .Append(numero.ToString(CultureInfo.InvariantCulture))
                    .Append("</Numero><Serie>CH02</Serie><Tipo>1</Tipo></IdentificacaoRps>")
                    .Append("<DataEmissao>2026-10-01T10:00:00</DataEmissao>")
                    .Append("<Servico><Valores><ValorServicos>100.00</ValorServicos>")
                    .Append("<ValorDeducoes>0.00</ValorDeducoes><IssRetido>2</IssRetido></Valores>")
                    .Append("<ItemListaServico>").Append(itemServico)
                    .Append("</ItemListaServico><Discriminacao>Teste CH-02</Discriminacao></Servico>")
                    .Append("<Tomador><IdentificacaoTomador><CpfCnpj><Cnpj>")
                    .Append(documento)
                    .Append("</Cnpj></CpfCnpj></IdentificacaoTomador><RazaoSocial>Tomador de teste</RazaoSocial>")
                    .Append("</Tomador></InfRps></Rps>");
            }

            xml.Append("</ListaRps></LoteRps></EnviarLoteRpsEnvio>");
            return xml.ToString();
        }

        private static void RemoverDadosDeTeste(long prestadorId)
        {
            using (OracleConnection conn = OracleHelper.AbrirConexao())
            using (OracleTransaction tx = conn.BeginTransaction())
            {
                OracleHelper.ExecuteNonQuery(
                    conn,
                    tx,
                    "DELETE FROM LOTES_RPS WHERE PRESTADOR_ID = :prestador",
                    OracleHelper.P("prestador", OracleDbType.Int64, prestadorId));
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

        private sealed class LoteEsperado
        {
            public string CodigoErro { get; private set; }
            public long PrimeiroNumero { get; private set; }

            public LoteEsperado(string codigoErro, long primeiroNumero)
            {
                CodigoErro = codigoErro;
                PrimeiroNumero = primeiroNumero;
            }
        }
    }
}
