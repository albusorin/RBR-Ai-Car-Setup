using System.Collections.Generic;

namespace RbrSetup.Core.Lsp
{
    /// <summary>Builds an LspDocument tree from .lsp text.</summary>
    public static class LspParser
    {
        public static LspDocument Parse(string source)
        {
            var reader = new TokenReader(LspTokenizer.Tokenize(source));
            var nodes = new List<LspNode>();

            while (reader.Peek.Kind != LspTokenKind.EndOfFile) nodes.Add(ParseNode(reader));

            return new LspDocument(nodes, reader.Next());
        }

        private static LspNode ParseNode(TokenReader reader)
        {
            var token = reader.Next();
            switch (token.Kind)
            {
                case LspTokenKind.OpenParen:
                    return ParseListBody(token, reader);
                case LspTokenKind.CloseParen:
                    throw new LspParseException("Unexpected ')' with no matching '('.", token.Line, token.Column);
                default:
                    return new LspAtom(token);
            }
        }

        private static LspList ParseListBody(LspToken openToken, TokenReader reader)
        {
            var children = new List<LspNode>();
            while (true)
            {
                var next = reader.Peek;
                if (next.Kind == LspTokenKind.CloseParen) return new LspList(openToken, children, reader.Next());
                if (next.Kind == LspTokenKind.EndOfFile)
                {
                    throw new LspParseException(
                        $"Missing ')' for '(' opened at line {openToken.Line}, column {openToken.Column}.",
                        next.Line, next.Column);
                }
                children.Add(ParseNode(reader));
            }
        }

        private sealed class TokenReader
        {
            private readonly List<LspToken> _tokens;
            private int _index;

            public TokenReader(List<LspToken> tokens) => _tokens = tokens;

            // The tokenizer always ends with EndOfFile, and the parser never reads past it.
            public LspToken Peek => _tokens[_index];
            public LspToken Next() => _tokens[_index++];
        }
    }
}
