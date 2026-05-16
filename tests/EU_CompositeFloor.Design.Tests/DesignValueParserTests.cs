using EU_CompositeFloor.Core.Design;
using Xunit;

namespace EU_CompositeFloor.Design.Tests
{
    public sealed class DesignValueParserTests
    {
        [Fact]
        public void ParseMaterials_S275_C30()
        {
            var mat = DesignValueParser.ParseMaterials("S275", "C30/37", 30);

            Assert.Equal(275, mat.SteelYieldStrengthMpa);
            Assert.Equal(30, mat.ConcreteCylinderStrengthMpa);
            Assert.True(mat.ConcreteModulusMpa > 20000);
        }
    }
}
