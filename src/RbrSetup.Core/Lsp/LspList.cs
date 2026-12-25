using System;
using System.Collections.Generic;
using System.Text;

namespace RbrSetup.Core.Lsp
{
    /// <summary>
    /// A parenthesised list. In setup files a list is a "block": an optional leading name string,
    /// followed by key/value entries, e.g.
    /// <code>("Car"  MaxSteeringLock 1.4  FrontRollBarStiffness 20000.0)</code>
    /// </summary>
    public sealed class LspList : LspNode
    {
        private readonly List<LspNode> _children;
        private List<LspEntry> _entries; // built lazily; the structure never changes after parsing

        internal LspList(LspToken openToken, List<LspNode> children, LspToken closeToken)
        {
            OpenToken = openToken;
            CloseToken = closeToken;
            _children = children;
            foreach (var child in _children) child.Parent = this;
        }

        public LspToken OpenToken { get; }
        public LspToken CloseToken { get; }
        public IReadOnlyList<LspNode> Children => _children;

        /// <summary>
        /// The block name: the leading string, e.g. "CarSetup", "Car" or ":-D" (without quotes).
        /// Null when the list does not start with a string.
        /// </summary>
        public string Name =>
            _children.Count > 0 && _children[0] is LspAtom atom && atom.IsString ? atom.StringValue : null;

        /// <summary>
        /// Key/value entries in file order. A symbol starts an entry; every following number, string
        /// or list belongs to it until the next symbol. That handles multi-value keys such as
        /// <c>vecTopMountPosition +0.54 -2.505 +0.70</c> and two entries written on one line.
        /// Items before the first key (such as the CarSetup list inside the outer wrapper) are not entries.
        /// </summary>
        public IReadOnlyList<LspEntry> Entries => _entries ?? (_entries = BuildEntries());

        /// <summary>First entry with this key (case-insensitive), or null.</summary>
        public LspEntry FindEntry(string key)
        {
            foreach (var entry in Entries)
            {
                if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)) return entry;
            }
            return null;
        }

        /// <summary>The nested block stored under a key, e.g. FindBlock("WheelLF"), or null.</summary>
        public LspList FindBlock(string key) => FindEntry(key)?.Block;

        private List<LspEntry> BuildEntries()
        {
            var entries = new List<LspEntry>();
            LspAtom key = null;
            var values = new List<LspNode>();

            int first = Name != null ? 1 : 0;
            for (int i = first; i < _children.Count; i++)
            {
                var node = _children[i];
                if (node is LspAtom atom && atom.IsSymbol)
                {
                    if (key != null) entries.Add(new LspEntry(key, values));
                    key = atom;
                    values = new List<LspNode>();
                }
                else if (key != null)
                {
                    values.Add(node);
                }
            }

            if (key != null) entries.Add(new LspEntry(key, values));
            return entries;
        }

        internal override void WriteTo(StringBuilder output)
        {
            output.Append(OpenToken.LeadingTrivia).Append(OpenToken.Text);
            foreach (var child in _children) child.WriteTo(output);
            output.Append(CloseToken.LeadingTrivia).Append(CloseToken.Text);
        }
    }
}
