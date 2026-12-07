using Microsoft.VisualStudio.TestTools.UnitTesting;
using NotaCarioca.Dominio;

namespace NotaCarioca.Testes
{
    [TestClass]
    public class ValidadorDocumentoTests
    {
        [TestMethod]
        public void Cnpj_Valido()
        {
            Assert.IsTrue(ValidadorDocumento.ValidarCnpj("11222333000181"));
            Assert.IsTrue(ValidadorDocumento.ValidarCnpj("11.222.333/0001-81"));
        }

        [TestMethod]
        public void Cnpj_DigitoErrado()
        {
            Assert.IsFalse(ValidadorDocumento.ValidarCnpj("11222333000182"));
        }

        [TestMethod]
        public void Cnpj_TodosIguais()
        {
            Assert.IsFalse(ValidadorDocumento.ValidarCnpj("11111111111111"));
        }

        [TestMethod]
        public void CnpjAlfanumerico_ValidoComDigitosVerificadoresDaReceita()
        {
            Assert.IsTrue(ValidadorDocumento.ValidarCnpj("12ABC34501DE35"));
            Assert.IsTrue(ValidadorDocumento.ValidarCpfOuCnpj("12.abc.345/01de-35"));
        }

        [TestMethod]
        public void CnpjAlfanumerico_RejeitaDigitoVerificadorInvalidoECaractereNaoAscii()
        {
            Assert.IsFalse(ValidadorDocumento.ValidarCnpj("12ABC34501DE36"));
            Assert.IsFalse(ValidadorDocumento.ValidarCnpj("12ABC34501DEA5"));
            Assert.IsFalse(ValidadorDocumento.ValidarCnpj("12ÄBC34501DE35"));
            Assert.IsFalse(ValidadorDocumento.ValidarCpfOuCnpj("12ABC34501DE35!"));
        }

        [TestMethod]
        public void Cpf_Valido()
        {
            Assert.IsTrue(ValidadorDocumento.ValidarCpf("52998224725"));
            Assert.IsTrue(ValidadorDocumento.ValidarCpfOuCnpj("529.982.247-25"));
            Assert.IsFalse(ValidadorDocumento.ValidarCpf("52998224726"));
        }

        [TestMethod]
        public void ParaNumero_RemoveMascara()
        {
            Assert.AreEqual(1234567000189L, ValidadorDocumento.ParaNumero("01.234.567/0001-89"));
        }

        [TestMethod]
        public void SomenteDigitos_Nulo()
        {
            Assert.AreEqual("", ValidadorDocumento.SomenteDigitos(null));
        }
    }
}
