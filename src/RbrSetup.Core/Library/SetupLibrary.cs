using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simple;

namespace RbrSetup.Core.Library
{
    public enum Surface
    {
        Unknown,
        Gravel,
        Tarmac,
        Snow
    }

    /// <summary>One setup file found in the RBR folder, with a few headline values for its tile.</summary>
    public sealed class SetupLibraryEntry
    {
        public string Path { get; internal set; }
        public string FileName { get; internal set; }

        /// <summary>File name without ".lsp".</summary>
        public string SetupName { get; internal set; }

        /// <summary>Name of the folder holding the file: usually the car.</summary>
        public string CarName { get; internal set; }

        /// <summary>Folder relative to the scanned root, e.g. "Cars\Lancer_Evo_VI"; "" for the root itself.</summary>
        public string RelativeFolder { get; internal set; }

        /// <summary>Guessed from the file name (gravel, tarmac/asphalt, snow).</summary>
        public Surface Surface { get; internal set; }

        /// <summary>Default setups are named "d_*.lsp" (e.g. d_gravel.lsp).</summary>
        public bool IsDefault { get; internal set; }

        public DateTime LastWriteUtc { get; internal set; }

        // Headline values in display units; null when the file lacks them.
        public double? FrontSprings { get; internal set; }   // N/mm
        public double? RearSprings { get; internal set; }    // N/mm
        public double? FrontRideHeight { get; internal set; } // mm
        public double? RearRideHeight { get; internal set; }  // mm
        public double? BrakeBias { get; internal set; }       // % front
        public double? FrontTyres { get; internal set; }      // bar
        public double? RearTyres { get; internal set; }       // bar

        public override string ToString() => Path;
    }

    /// <summary>
    /// Finds car setups under a folder (normally the RBR install). RBR versions and plugin packs keep
    /// setups in different places, so instead of assuming a layout this walks every subfolder and keeps
    /// the .lsp files that really contain a ("CarSetup" ...) block. Folders it can't read are skipped.
    /// </summary>
    public static class SetupLibrary
    {
        public const int DefaultMaxFiles = 5000;
        private const int MaxFileBytes = 512 * 1024; // setups are a few KB; anything this big is something else
        private const int HeaderBytes = 4096;
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        /// <param name="root">Folder to search, including all subfolders.</param>
        /// <param name="cancellation">Stops the scan (throws OperationCanceledException).</param>
        /// <param name="progress">Reports the number of setups found so far.</param>
        /// <param name="maxFiles">Stops after this many .lsp files have been looked at.</param>
        public static IReadOnlyList<SetupLibraryEntry> Scan(
            string root, CancellationToken cancellation = default, IProgress<int> progress = null, int maxFiles = DefaultMaxFiles)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return Array.Empty<SetupLibraryEntry>();

            root = System.IO.Path.GetFullPath(root);
            var entries = new List<SetupLibraryEntry>();
            int looked = 0;

            foreach (string file in EnumerateLspFiles(root, cancellation))
            {
                cancellation.ThrowIfCancellationRequested();
                if (++looked > maxFiles) break;

                var entry = TryRead(root, file);
                if (entry == null) continue;

                entries.Add(entry);
                progress?.Report(entries.Count);
            }

            return entries
                .OrderBy(e => e.CarName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.RelativeFolder, StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(e => e.IsDefault)
                .ThenBy(e => e.SetupName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>True when the start of a file contains the ("CarSetup" ...) block name.</summary>
        public static bool LooksLikeSetup(byte[] bytes)
        {
            if (bytes == null) return false;
            string head = Latin1.GetString(bytes, 0, Math.Min(bytes.Length, HeaderBytes));
            return head.IndexOf("\"CarSetup\"", StringComparison.Ordinal) >= 0;
        }

        public static Surface DetectSurface(string fileName)
        {
            string name = (fileName ?? "").ToLowerInvariant();
            if (name.Contains("gravel")) return Surface.Gravel;
            if (name.Contains("tarmac") || name.Contains("asphalt")) return Surface.Tarmac;
            if (name.Contains("snow")) return Surface.Snow;
            return Surface.Unknown;
        }

        // ------------------------------------------------------------------ internals

        /// <summary>Depth-first walk that skips folders it may not read, instead of failing the whole scan.</summary>
        private static IEnumerable<string> EnumerateLspFiles(string root, CancellationToken cancellation)
        {
            var folders = new Stack<string>();
            folders.Push(root);

            while (folders.Count > 0)
            {
                cancellation.ThrowIfCancellationRequested();
                string folder = folders.Pop();

                string[] files, subfolders;
                try
                {
                    files = Directory.GetFiles(folder, "*.lsp");
                    subfolders = Directory.GetDirectories(folder);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (string file in files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase)) yield return file;
                foreach (string sub in subfolders.OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase)) folders.Push(sub);
            }
        }

        private static SetupLibraryEntry TryRead(string root, string file)
        {
            byte[] bytes;
            try
            {
                var info = new FileInfo(file);
                if (info.Length > MaxFileBytes) return null;
                bytes = File.ReadAllBytes(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }

            if (!LooksLikeSetup(bytes)) return null;

            CarSetup setup;
            try
            {
                setup = SetupFile.Parse(bytes).Setup;
            }
            catch (FormatException)
            {
                return null; // looks like a setup but doesn't parse: not something we can open
            }

            string folder = System.IO.Path.GetDirectoryName(file) ?? root;
            string fileName = System.IO.Path.GetFileName(file);

            return new SetupLibraryEntry
            {
                Path = file,
                FileName = fileName,
                SetupName = System.IO.Path.GetFileNameWithoutExtension(file),
                CarName = string.Equals(folder, root, StringComparison.OrdinalIgnoreCase)
                    ? System.IO.Path.GetFileName(root)
                    : System.IO.Path.GetFileName(folder),
                RelativeFolder = Relative(root, folder),
                Surface = DetectSurface(fileName),
                IsDefault = fileName.StartsWith("d_", StringComparison.OrdinalIgnoreCase),
                LastWriteUtc = SafeLastWrite(file),
                FrontSprings = Value(setup, "front-springs"),
                RearSprings = Value(setup, "rear-springs"),
                FrontRideHeight = Value(setup, "front-ride-height"),
                RearRideHeight = Value(setup, "rear-ride-height"),
                BrakeBias = Value(setup, "brake-bias"),
                FrontTyres = Value(setup, "front-tyres"),
                RearTyres = Value(setup, "rear-tyres")
            };
        }

        private static double? Value(CarSetup setup, string simpleControlId)
        {
            var control = SimpleCatalog.Get(simpleControlId);
            return control.IsAvailable(setup) ? control.GetDisplay(setup) : null;
        }

        private static string Relative(string root, string folder)
        {
            if (string.Equals(folder, root, StringComparison.OrdinalIgnoreCase)) return "";
            string prefix = root.EndsWith(System.IO.Path.DirectorySeparatorChar.ToString()) ? root : root + System.IO.Path.DirectorySeparatorChar;
            return folder.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? folder.Substring(prefix.Length) : folder;
        }

        private static DateTime SafeLastWrite(string file)
        {
            try
            {
                return File.GetLastWriteTimeUtc(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return DateTime.MinValue;
            }
        }
    }
}
