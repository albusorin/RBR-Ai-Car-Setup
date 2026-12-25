using System;
using System.Collections.Generic;
using RbrSetup.Core.Lsp;
using RbrSetup.Core.Parameters;

namespace RbrSetup.Core.Setup
{
    /// <summary>Result of writing a CarSetup back into a document.</summary>
    public sealed class MapperWriteResult
    {
        internal MapperWriteResult(int changedCount, IReadOnlyList<ParameterDefinition> skipped)
        {
            ChangedCount = changedCount;
            Skipped = skipped;
        }

        /// <summary>How many numbers in the document were rewritten.</summary>
        public int ChangedCount { get; }

        /// <summary>Parameters with a value in the setup that the document does not contain.</summary>
        public IReadOnlyList<ParameterDefinition> Skipped { get; }
    }

    /// <summary>
    /// Copies values between the generic .lsp tree and the typed CarSetup, using the catalog's bindings.
    /// Writing only touches numbers whose value actually changed, so everything else in the file,
    /// including keys the editor does not know about, stays exactly as it was.
    /// </summary>
    public static class CarSetupMapper
    {
        public static CarSetup Read(LspDocument document)
        {
            var root = FindRoot(document);
            var setup = new CarSetup();

            foreach (var definition in ParameterCatalog.All)
            {
                var entry = root.FindBlock(definition.BlockKey)?.FindEntry(definition.EntryKey);
                if (entry != null && entry.TryGetNumber(definition.ValueIndex, out double value))
                    setup.Load(definition, value);
            }

            return setup;
        }

        public static MapperWriteResult Write(CarSetup setup, LspDocument document)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));

            var root = FindRoot(document);
            var skipped = new List<ParameterDefinition>();
            int changed = 0;

            foreach (var definition in setup.PresentParameters)
            {
                double value = setup.Get(definition).Value;
                var entry = root.FindBlock(definition.BlockKey)?.FindEntry(definition.EntryKey);

                if (entry == null || !entry.TryGetNumber(definition.ValueIndex, out double current))
                {
                    skipped.Add(definition);
                    continue;
                }

                // Exact comparison on purpose: an unedited value equals what was parsed, so its text is kept.
                if (current.Equals(value)) continue;

                entry.SetNumber(value, definition.ValueIndex);
                changed++;
            }

            return new MapperWriteResult(changed, skipped);
        }

        private static LspList FindRoot(LspDocument document)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));
            return document.FindList(LspKeys.CarSetupBlock)
                   ?? throw new FormatException("Not an RBR car setup: no (\"CarSetup\" ...) block found.");
        }
    }
}
