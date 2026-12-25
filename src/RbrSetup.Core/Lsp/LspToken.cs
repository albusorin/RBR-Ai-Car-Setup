namespace RbrSetup.Core.Lsp
{
    /// <summary>
    /// One token plus the "trivia" (whitespace and ; comments) that came before it.
    /// Writing every token's LeadingTrivia + Text in order reproduces the source exactly,
    /// which is what makes byte-identical round-trips possible.
    /// </summary>
    public sealed class LspToken
    {
        internal LspToken(LspTokenKind kind, string leadingTrivia, string text, int offset, int line, int column)
        {
            Kind = kind;
            LeadingTrivia = leadingTrivia;
            Text = text;
            Offset = offset;
            Line = line;
            Column = column;
        }

        public LspTokenKind Kind { get; }

        /// <summary>Whitespace and comments between the previous token and this one, verbatim.</summary>
        public string LeadingTrivia { get; }

        /// <summary>The token text exactly as written (strings include their quotes, numbers keep "+0.54" style).</summary>
        public string Text { get; internal set; }

        /// <summary>Character offset of Text in the original source. Not updated after edits.</summary>
        public int Offset { get; }

        /// <summary>1-based line in the original source.</summary>
        public int Line { get; }

        /// <summary>1-based column in the original source.</summary>
        public int Column { get; }

        public override string ToString() => $"{Kind} '{Text}' at {Line}:{Column}";
    }
}
