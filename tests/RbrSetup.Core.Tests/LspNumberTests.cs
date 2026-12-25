using System.Globalization;
using RbrSetup.Core.Lsp;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class LspNumberTests
    {
        [Theory]
        [InlineData("50000", 52500.0, "52500")]
        [InlineData("50000", 52500.5, "52500.5")]
        [InlineData("0.0", 0.0625, "0.0625")]
        [InlineData("1.0", 1.0, "1.0")]
        [InlineData("+0.3358", 0.34, "+0.3400")]
        [InlineData("+0.54", -0.5, "-0.50")]
        [InlineData("-0.08", -0.1, "-0.10")]
        [InlineData("-0.08", 0.05, "0.05")]
        [InlineData("05.56", 6.0, "06.00")]
        [InlineData("00.0", 0.0, "00.0")]
        [InlineData("0.010000", 0.02, "0.020000")]
        [InlineData("6500000", 7000000.0, "7000000")]
        [InlineData("0.1", 0.1 + 0.2, "0.3")]
        public void Formats_in_the_style_of_the_template(string template, double value, string expected)
        {
            Assert.Equal(expected, LspNumber.Format(value, template));
        }

        [Fact]
        public void Parsing_and_formatting_ignore_the_current_culture()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                // Romanian uses a decimal comma; RBR files always use a dot.
                CultureInfo.CurrentCulture = new CultureInfo("ro-RO");

                Assert.True(LspNumber.TryParse("1.4", out double value));
                Assert.Equal(1.4, value);
                Assert.Equal("1.25", LspNumber.Format(1.25, "1.4"));

                var car = SampleFiles.LoadCarSetup(SampleFiles.Gravel).FindBlock("Car");
                Assert.Equal(1.35, car.FindEntry("MaxSteeringLock").GetNumber());
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Fact]
        public void Rejects_non_finite_values()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => LspNumber.Format(double.NaN, "1.0"));
        }
    }
}
