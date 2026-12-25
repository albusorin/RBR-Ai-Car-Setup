namespace RbrSetup.Core.Lsp
{
    /// <summary>Kinds of tokens found in an RBR .lsp file.</summary>
    public enum LspTokenKind
    {
        OpenParen,
        CloseParen,

        /// <summary>A double-quoted string such as "CarSetup" or ":-D". The token text includes the quotes.</summary>
        String,

        /// <summary>A numeric literal such as 50000, -0.08, +0.54 or 05.56.</summary>
        Number,

        /// <summary>Any other bare word; in setup files these are keys such as SpringStiffness.</summary>
        Symbol,

        /// <summary>End of input. Its leading trivia holds the whitespace/comments after the last token.</summary>
        EndOfFile
    }
}
