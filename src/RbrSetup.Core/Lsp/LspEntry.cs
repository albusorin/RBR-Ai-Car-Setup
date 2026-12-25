using System;
using System.Collections.Generic;

namespace RbrSetup.Core.Lsp
{
    /// <summary>
    /// A key and its values inside a block, e.g. <c>SpringStiffness 50000</c>,
    /// <c>vecTopMountPosition +0.54 -2.505 +0.70</c> or <c>WheelLF (":-D" ...)</c>.
    /// This is a view over the tree: editing a value edits the underlying atom.
    /// </summary>
    public sealed class LspEntry
    {
        internal LspEntry(LspAtom keyAtom, List<LspNode> values)
        {
            KeyAtom = keyAtom;
            Values = values;
        }

        public LspAtom KeyAtom { get; }
        public string Key => KeyAtom.Text;
        public IReadOnlyList<LspNode> Values { get; }

        /// <summary>The nested block when the only value is a list; otherwise null.</summary>
        public LspList Block => Values.Count == 1 ? Values[0] as LspList : null;

        /// <summary>The atom at a value position, or null if missing or not an atom.</summary>
        public LspAtom GetValueAtom(int index = 0) =>
            index >= 0 && index < Values.Count ? Values[index] as LspAtom : null;

        public bool TryGetNumber(out double value) => TryGetNumber(0, out value);

        public bool TryGetNumber(int index, out double value)
        {
            var atom = GetValueAtom(index);
            if (atom != null) return atom.TryGetNumber(out value);
            value = 0;
            return false;
        }

        public double GetNumber(int index = 0)
        {
            if (!TryGetNumber(index, out double value))
                throw new InvalidOperationException(
                    $"Entry '{Key}' (line {KeyAtom.Token.Line}) has no number at position {index}.");
            return value;
        }

        public void SetNumber(double value, int index = 0)
        {
            var atom = GetValueAtom(index);
            if (atom == null || !atom.IsNumber)
                throw new InvalidOperationException(
                    $"Entry '{Key}' (line {KeyAtom.Token.Line}) has no number at position {index}.");
            atom.SetNumber(value);
        }

        public override string ToString() => $"{Key} ({Values.Count} value(s))";
    }
}
