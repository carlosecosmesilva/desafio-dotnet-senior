using Microsoft.VisualStudio.TestTools.UnitTesting;
using NotaCarioca.Servicos;

namespace NotaCarioca.Testes
{
    [TestClass]
    public class LeitorLoteRpsTests
    {
        [TestMethod]
        public void SerieValida_RejeitaValorAusenteOuEmBranco()
        {
            Assert.IsFalse(LeitorLoteRps.SerieValida(null));
            Assert.IsFalse(LeitorLoteRps.SerieValida(""));
            Assert.IsFalse(LeitorLoteRps.SerieValida("   "));
            Assert.IsFalse(LeitorLoteRps.SerieValida("CH02AB"));
        }

        [TestMethod]
        public void SerieValida_AceitaSerieInformada()
        {
            Assert.IsTrue(LeitorLoteRps.SerieValida("CH02A"));
        }
    }
}
