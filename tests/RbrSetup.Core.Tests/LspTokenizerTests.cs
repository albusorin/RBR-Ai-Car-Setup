using System.Linq;
using RbrSetup.Core.Lsp;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class LspTokenizerTests
    {
        [Fact]
        public void Produces_expected_token_kinds()
        {
            var tokens = LspTokenizer.Tokenize("(\"Car\" MaxSteeringLock 1.4)");

            Assert.Equal(
                new[]
                {
                    LspTokenKind.OpenParen, LspTokenKind.String, LspTokenKind.Symbol,
                    LspTokenKind.Number, LspTokenKind.CloseParen, LspTokenKind.EndOfFile
                },
                tokens.Select(t => t.Kind));
        }

        [Theory]
        [InlineData("50000", LspTokenKind.Number)]
        [InlineData("-0.08", LspTokenKind.Number)]
        [InlineData("+0.54", LspTokenKind.Number)]
        [InlineData("05.56", LspTokenKind.Number)]
        [InlineData("0.0300000", LspTokenKind.Number)]
        [InlineData("1e3", LspTokenKind.Number)]
        [InlineData("GearId0", LspTokenKind.Symbol)]
        [InlineData("vecTopMountPosition", LspTokenKind.Symbol)]
        [InlineData("+", LspTokenKind.Symbol)]
        [InlineData("-", LspTokenKind.Symbol)]
        [InlineData("\":-D\"", LspTokenKind.String)]
        public void Classifies_single_tokens(string text, LspTokenKind expected)
        {
            var tokens = LspTokenizer.Tokenize(text);

            Assert.Equal(expected, tokens[0].Kind);
            Assert.Equal(text, tokens[0].Text);
        }

        [Fact]
        public void Whitespace_and_comments_become_leading_trivia()
        {
            var tokens = LspTokenizer.Tokenize("(A ; note\r\n\t)  ");

            var close = tokens[2];
            Assert.Equal(LspTokenKind.CloseParen, close.Kind);
            Assert.Equal(" ; note\r\n\t", close.LeadingTrivia);
            Assert.Equal("  ", tokens[3].LeadingTrivia); // EndOfFile carries trailing trivia
        }

        [Fact]
        public void Tracks_line_and_column()
        {
            var tokens = LspTokenizer.Tokenize("(A\r\n  B)");

            var b = tokens[2];
            Assert.Equal("B", b.Text);
            Assert.Equal(2, b.Line);
            Assert.Equal(3, b.Column);
        }

        [Fact]
        public void Unterminated_string_reports_position()
        {
            var ex = Assert.Throws<LspParseException>(() => LspTokenizer.Tokenize("(\n \"Car"));

            Assert.Equal(2, ex.Line);
            Assert.Equal(2, ex.Column);
        }
    }
}
