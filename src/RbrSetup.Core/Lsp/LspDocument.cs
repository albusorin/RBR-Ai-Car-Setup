using System;
using System.Collections.Generic;

namespace RbrSetup.Core.Lsp
{
    /// <summary>A parsed .lsp file: its top-level nodes plus whatever trivia follows the last token.</summary>
    public sealed class LspDocument
    {
        private readonly List<LspNode> _nodes;
        private readonly LspToken _endOfFile;

        internal LspDocument(List<LspNode> nodes, LspToken endOfFile)
        {
            _nodes = nodes;
            _endOfFile = endOfFile;
        }

        public IReadOnlyList<LspNode> Nodes => _nodes;

        /// <summary>Whitespace/comments after the last token (often just a final newline, or nothing).</summary>
        public string TrailingTrivia => _endOfFile.LeadingTrivia;

        /// <summary>True when the file started with a UTF-8 byte order mark; the writer restores it.</summary>
        public bool HasUtf8Bom { get; set; }

        /// <summary>Every list in the document, depth-first in file order.</summary>
        public IEnumerable<LspList> DescendantLists()
        {
            var stack = new Stack<LspNode>();
            for (int i = _nodes.Count - 1; i >= 0; i--) stack.Push(_nodes[i]);

            while (stack.Count > 0)
            {
                if (!(stack.Pop() is LspList list)) continue;
                yield return list;
                for (int i = list.Children.Count - 1; i >= 0; i--) stack.Push(list.Children[i]);
            }
        }

        /// <summary>First list whose name string matches exactly, e.g. FindList("CarSetup"); null if none.</summary>
        public LspList FindList(string name)
        {
            foreach (var list in DescendantLists())
            {
                if (string.Equals(list.Name, name, StringComparison.Ordinal)) return list;
            }
            return null;
        }
    }
}
