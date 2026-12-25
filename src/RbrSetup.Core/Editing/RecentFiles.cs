using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RbrSetup.Core.Editing
{
    /// <summary>
    /// Most recently used files, newest first, without duplicates. Paths are compared
    /// case-insensitively, as on Windows.
    /// </summary>
    public sealed class RecentFiles
    {
        private readonly List<string> _items = new List<string>();

        public RecentFiles(int capacity = 10, IEnumerable<string> initial = null)
        {
            Capacity = Math.Max(1, capacity);
            if (initial == null) return;

            // The stored list is newest first; adding oldest first keeps that order.
            foreach (string path in initial.Reverse()) Add(path);
        }

        public int Capacity { get; }

        public IReadOnlyList<string> Items => _items;

        /// <summary>Moves (or adds) a file to the top of the list.</summary>
        public void Add(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            string normalized = Normalize(path);
            Remove(normalized);
            _items.Insert(0, normalized);
            if (_items.Count > Capacity) _items.RemoveRange(Capacity, _items.Count - Capacity);
        }

        public bool Remove(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string normalized = Normalize(path);
            return _items.RemoveAll(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)) > 0;
        }

        /// <summary>Drops entries for files that no longer exist. Returns how many were removed.</summary>
        public int RemoveMissing(Func<string, bool> exists)
        {
            if (exists == null) throw new ArgumentNullException(nameof(exists));
            return _items.RemoveAll(p => !exists(p));
        }

        public void Clear() => _items.Clear();

        private static string Normalize(string path)
        {
            try
            {
                return Path.GetFullPath(path.Trim());
            }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException)
            {
                return path.Trim();
            }
        }
    }
}
