using System;
using RbrSetup.Core.Lsp;

namespace RbrSetup.Core.Setup
{
    /// <summary>
    /// A setup file on disk: the lossless document plus the typed values read from it.
    /// Edit Setup, then Save; the document keeps everything the editor does not model.
    /// </summary>
    public sealed class SetupFile
    {
        private SetupFile(LspDocument document, string path)
        {
            Document = document;
            Setup = CarSetupMapper.Read(document);
            Path = path;
        }

        public LspDocument Document { get; }
        public CarSetup Setup { get; }

        /// <summary>Where the file was loaded from or last saved to; null for files parsed from memory.</summary>
        public string Path { get; private set; }

        public static SetupFile Load(string path) => new SetupFile(LspFile.Load(path), path);

        public static SetupFile Parse(byte[] bytes) => new SetupFile(LspFile.Parse(bytes), null);

        /// <summary>Applies the current values to the document and returns the file bytes.</summary>
        public byte[] ToBytes()
        {
            CarSetupMapper.Write(Setup, Document);
            return LspFile.ToBytes(Document);
        }

        /// <summary>Saves to the given path, or back to Path when none is given.</summary>
        public void Save(string path = null)
        {
            string target = path ?? Path ?? throw new InvalidOperationException("No path to save to.");
            CarSetupMapper.Write(Setup, Document);
            LspFile.Save(Document, target);
            Path = target;
        }
    }
}
