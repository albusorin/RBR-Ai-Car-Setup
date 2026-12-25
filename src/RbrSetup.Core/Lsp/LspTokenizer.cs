using System;
using System.Collections.Generic;

namespace RbrSetup.Core.Lsp
{
    /// <summary>
    /// Splits .lsp text into tokens. Nothing is discarded: whitespace and ; comments are attached
    /// to the following token as leading trivia, and the final trivia goes on the EndOfFile token.
    /// </summary>
    public static class LspTokenizer
    {
        public static List<LspToken> Tokenize(string source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var tokens = new List<LspToken>();
            var cursor = new Cursor(source);

            while (true)
            {
                int triviaStart = cursor.Position;
                SkipTrivia(cursor);
                string trivia = source.Substring(triviaStart, cursor.Position - triviaStart);

                int start = cursor.Position;
                int line = cursor.Line;
                int column = cursor.Column;

                if (cursor.AtEnd)
                {
                    tokens.Add(new LspToken(LspTokenKind.EndOfFile, trivia, string.Empty, start, line, column));
                    return tokens;
                }

                LspTokenKind kind;
                char c = cursor.Current;
                if (c == '(')
                {
                    cursor.Advance();
                    kind = LspTokenKind.OpenParen;
                }
                else if (c == ')')
                {
                    cursor.Advance();
                    kind = LspTokenKind.CloseParen;
                }
                else if (c == '"')
                {
                    ReadString(cursor, line, column);
                    kind = LspTokenKind.String;
                }
                else
                {
                    ReadBareWord(cursor);
                    string word = source.Substring(start, cursor.Position - start);
                    kind = LspNumber.IsNumberText(word) ? LspTokenKind.Number : LspTokenKind.Symbol;
                }

                string text = source.Substring(start, cursor.Position - start);
                tokens.Add(new LspToken(kind, trivia, text, start, line, column));
            }
        }

        /// <summary>Characters that end a bare word (symbol or number).</summary>
        internal static bool IsDelimiter(char c) =>
            char.IsWhiteSpace(c) || c == '(' || c == ')' || c == '"' || c == ';';

        private static void SkipTrivia(Cursor cursor)
        {
            while (!cursor.AtEnd)
            {
                char c = cursor.Current;
                if (char.IsWhiteSpace(c))
                {
                    cursor.Advance();
                }
                else if (c == ';')
                {
                    // Line comment: runs to (not including) the newline, which is consumed as whitespace.
                    while (!cursor.AtEnd && cursor.Current != '\n') cursor.Advance();
                }
                else
                {
                    return;
                }
            }
        }

        private static void ReadString(Cursor cursor, int line, int column)
        {
            cursor.Advance(); // opening quote
            // No escape sequences: none appear in RBR files, so a string simply ends at the next quote.
            while (!cursor.AtEnd && cursor.Current != '"') cursor.Advance();
            if (cursor.AtEnd) throw new LspParseException("Unterminated string.", line, column);
            cursor.Advance(); // closing quote
        }

        private static void ReadBareWord(Cursor cursor)
        {
            while (!cursor.AtEnd && !IsDelimiter(cursor.Current)) cursor.Advance();
        }

        /// <summary>Walks the source while tracking 1-based line/column (CRLF counts as one line break).</summary>
        private sealed class Cursor
        {
            private readonly string _source;

            public Cursor(string source) => _source = source;

            public int Position { get; private set; }
            public int Line { get; private set; } = 1;
            public int Column { get; private set; } = 1;
            public bool AtEnd => Position >= _source.Length;
            public char Current => _source[Position];

            public void Advance()
            {
                if (_source[Position] == '\n')
                {
                    Line++;
                    Column = 1;
                }
                else if (_source[Position] != '\r')
                {
                    Column++;
                }
                Position++;
            }
        }
    }
}
