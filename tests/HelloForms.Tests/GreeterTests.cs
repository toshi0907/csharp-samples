using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HelloForms.Tests
{
    [TestClass]
    public class GreeterTests
    {
        [TestMethod]
        public void Greet_TrimsName()
        {
            Assert.AreEqual("こんにちは、太郎さん！", Greeter.Greet(" 太郎 "));
        }

        [TestMethod]
        public void Greet_EmptyName_AsksForName()
        {
            Assert.AreEqual("名前を入力してください。", Greeter.Greet(""));
        }
    }
}
