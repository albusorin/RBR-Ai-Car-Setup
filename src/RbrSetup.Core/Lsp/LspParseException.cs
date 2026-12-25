using System;

namespace RbrSetup.Core.Lsp
{
    /// <summary>Thrown when an .lsp file is malformed. Line and Column are 1-based.</summary>
    public sealed class LspParseException : FormatException
    {
        public LspParseException(string message, int line, int column)
            : base($"{message} (line {line}, column {column})")
        {
            Line = line;
            Column = column;
        }

        public int Line { get; }
        public int Column { get; }
    }
}
