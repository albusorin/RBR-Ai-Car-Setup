using System;
using System.IO;
using System.Text;

namespace RbrSetup.Core.Lsp
{
    /// <summary>
    /// Loads and saves .lsp files as bytes so encoding and line endings survive unchanged.
    /// </summary>
    public static class LspFile
    {
        private static readonly byte[] Utf8Bom = { 0xEF, 0xBB, 0xBF };

        // ISO-8859-1 maps each byte 0-255 to the char with the same code, so decoding and re-encoding
        // is lossless for any byte sequence. (Encoding.Latin1 is .NET 5+, so use the code page number.)
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        public static LspDocument Load(string path) => Parse(File.ReadAllBytes(path));

        public static LspDocument Parse(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));

            bool hasBom = StartsWithBom(bytes);
            string text = hasBom
                ? Utf8NoBom.GetString(bytes, Utf8Bom.Length, bytes.Length - Utf8Bom.Length)
                : Latin1.GetString(bytes);

            var document = LspParser.Parse(text);
            document.HasUtf8Bom = hasBom;
            return document;
        }

        public static byte[] ToBytes(LspDocument document)
        {
            string text = LspWriter.Write(document);
            if (!document.HasUtf8Bom) return Latin1.GetBytes(text);

            byte[] body = Utf8NoBom.GetBytes(text);
            var result = new byte[Utf8Bom.Length + body.Length];
            Buffer.BlockCopy(Utf8Bom, 0, result, 0, Utf8Bom.Length);
            Buffer.BlockCopy(body, 0, result, Utf8Bom.Length, body.Length);
            return result;
        }

        /// <summary>
        /// Writes to a temporary file first and then swaps it in, so a crash mid-save
        /// never leaves a half-written setup behind.
        /// </summary>
        public static void Save(LspDocument document, string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));

            byte[] bytes = ToBytes(document);
            string tempPath = path + ".tmp";
            File.WriteAllBytes(tempPath, bytes);

            if (File.Exists(path)) File.Replace(tempPath, path, null);
            else File.Move(tempPath, path);
        }

        private static bool StartsWithBom(byte[] bytes) =>
            bytes.Length >= 3 && bytes[0] == Utf8Bom[0] && bytes[1] == Utf8Bom[1] && bytes[2] == Utf8Bom[2];
    }
}
