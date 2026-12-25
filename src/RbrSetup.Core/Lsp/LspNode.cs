using System.Text;

namespace RbrSetup.Core.Lsp
{
    /// <summary>Base class for tree nodes: either an atom (string, number, symbol) or a parenthesised list.</summary>
    public abstract class LspNode
    {
        /// <summary>The list containing this node, or null for a top-level node.</summary>
        public LspList Parent { get; internal set; }

        /// <summary>Appends this node's exact source text, including leading trivia.</summary>
        internal abstract void WriteTo(StringBuilder output);

        public override string ToString()
        {
            var sb = new StringBuilder();
            WriteTo(sb);
            return sb.ToString();
        }
    }
}
