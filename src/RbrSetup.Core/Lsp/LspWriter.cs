using System;
using System.IO;
using System.Text;

namespace RbrSetup.Core.Lsp
{
    /// <summary>
    /// Turns a document back into text. Every token is written with its original trivia, so an
    /// unedited document reproduces its source exactly; edited atoms change only their own text.
    /// </summary>
    public static class LspWriter
    {
        public static string Write(LspDocument document)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));

            var output = new StringBuilder();
            foreach (var node in document.Nodes) node.WriteTo(output);
            output.Append(document.TrailingTrivia);
            return output.ToString();
        }

        public static void Write(LspDocument document, TextWriter writer)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));
            writer.Write(Write(document));
        }
    }
}
