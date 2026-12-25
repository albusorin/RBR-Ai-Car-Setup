using System;
using System.Text;

namespace RbrSetup.Core.Lsp
{
    /// <summary>A single string, number or symbol in the tree.</summary>
    public sealed class LspAtom : LspNode
    {
        internal LspAtom(LspToken token) => Token = token;

        public LspToken Token { get; }
        public LspTokenKind Kind => Token.Kind;
        public string Text => Token.Text;

        public bool IsNumber => Kind == LspTokenKind.Number;
        public bool IsString => Kind == LspTokenKind.String;
        public bool IsSymbol => Kind == LspTokenKind.Symbol;

        /// <summary>For strings, the text without quotes (":-D" → :-D); otherwise null.</summary>
        public string StringValue => IsString ? Text.Substring(1, Text.Length - 2) : null;

        public bool TryGetNumber(out double value)
        {
            if (IsNumber) return LspNumber.TryParse(Text, out value);
            value = 0;
            return false;
        }

        public double GetNumber()
        {
            if (!TryGetNumber(out double value))
                throw new InvalidOperationException($"'{Text}' at line {Token.Line} is not a number.");
            return value;
        }

        /// <summary>Replaces a number, keeping the original formatting style (see LspNumber.Format).</summary>
        public void SetNumber(double value)
        {
            if (!IsNumber)
                throw new InvalidOperationException($"'{Text}' at line {Token.Line} is not a number.");
            Token.Text = LspNumber.Format(value, Text);
        }

        /// <summary>
        /// Replaces the raw text. The new text must be exactly one token of the same kind,
        /// so an edit can never change the structure of the file.
        /// </summary>
        public void SetRawText(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));

            var tokens = LspTokenizer.Tokenize(text);
            bool isSingleCleanToken = tokens.Count == 2
                                      && tokens[0].LeadingTrivia.Length == 0
                                      && tokens[1].LeadingTrivia.Length == 0
                                      && tokens[0].Kind == Kind;
            if (!isSingleCleanToken)
                throw new ArgumentException($"'{text}' is not a single {Kind} token.", nameof(text));

            Token.Text = text;
        }

        internal override void WriteTo(StringBuilder output)
        {
            output.Append(Token.LeadingTrivia).Append(Token.Text);
        }
    }
}
