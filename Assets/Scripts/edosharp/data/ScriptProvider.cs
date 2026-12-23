
using System;
using System.Collections.Generic;
using System.IO;

namespace Edosharp.Data
{
    public static class ScriptProvider
    {
        private static readonly string[] _searchDirs = {
    "",
    "official",
    "pre-release",
    "unofficial",
    "rush",
    "skill",
    "goat",
    "pre-errata",
};

        private static readonly Dictionary<string, byte[]> _cache = new(StringComparer.OrdinalIgnoreCase);

        public static byte[] GetScript(string file, string path)
        {
            if (string.IsNullOrEmpty(file))
                return null;

            if (_cache.TryGetValue(file, out var cached))
                return cached;

            foreach (var dir in _searchDirs)
            {
                var fullPath = Path.Combine(path, dir, file);
                if (File.Exists(fullPath))
                {
                    var data = File.ReadAllBytes(fullPath);
                    if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) //strips BOM
                        data = data[3..];
                    _cache[file] = data;
                    return data;
                }
            }

            _cache[file] = null;
            return null;
        }
    }
}