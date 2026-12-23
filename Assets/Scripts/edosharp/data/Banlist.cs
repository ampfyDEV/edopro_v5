using System;
using System.Collections.Generic;
using System.IO;

namespace Edosharp.Data
{
    public sealed class Banlist
    {
        private const uint HashMagic = 0x7DFCEE6Au;

        public string Name { get; }
        public uint Hash { get; }
        public bool IsWhitelist { get; }
        public IReadOnlyDictionary<uint, int> Limits => _limits;

        private readonly Dictionary<uint, int> _limits;

        public Banlist(string name, uint hash, bool isWhitelist, Dictionary<uint, int> limits)
        {
            Name = name ?? string.Empty;
            Hash = hash;
            IsWhitelist = isWhitelist;
            _limits = limits ?? new Dictionary<uint, int>();
        }

        /// <summary>
        /// Checks if <paramref name="totalCount"/> copies of <paramref name="code"/> (with optional <paramref name="alias"/>)
        /// are legal under this banlist (Multirole: Context.cpp:377-396).
        /// </summary>
        public bool IsAllowed(uint code, int totalCount, uint alias = 0)
        {
            if (!_limits.TryGetValue(code, out int limit))
            {
                bool canUseAlias = alias != 0 && (!IsWhitelist || IsInArtworkRange(code, alias));
                if (!canUseAlias || !_limits.TryGetValue(alias, out limit))
                    return !IsWhitelist;
            }
            return totalCount <= limit;
        }

        private static bool IsInArtworkRange(uint code, uint alias)
        {
            const uint maxDistance = 10u;
            return unchecked(alias - code) < maxDistance || unchecked(code - alias) < maxDistance;
        }

        public static List<Banlist> LoadFile(string path)
        {
            var results = new List<Banlist>();
            if (!File.Exists(path))
                throw new FileNotFoundException("Banlist file not found", path);

            string currentName = null;
            uint hash = HashMagic;
            bool whitelist = false;
            var dict = new Dictionary<uint, int>();

            void CommitCurrent()
            {
                if (currentName == null || hash == HashMagic)
                    return;
                results.Add(new Banlist(currentName, hash, whitelist, new Dictionary<uint, int>(dict)));
            }

            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;

                if (line.Contains("$whitelist", StringComparison.OrdinalIgnoreCase))
                {
                    whitelist = true;
                    continue;
                }

                if (line[0] == '!')
                {
                    CommitCurrent();
                    currentName = line.Substring(1).Trim();
                    hash = HashMagic;
                    whitelist = false;
                    dict.Clear();
                    continue;
                }

                if (line[0] >= '0' && line[0] <= '9')
                {
                    int sep = line.IndexOf(' ');
                    if (sep < 0) continue;

                    if (!uint.TryParse(line.Substring(0, sep), out uint code) || code == 0)
                        continue;

                    // Parse signed integer count right after the first space (ignoring trailing comments like "--Card Name")
                    int i = sep + 1;
                    while (i < line.Length && line[i] == ' ') i++;
                    int start = i;
                    if (i < line.Length && line[i] == '-') i++;
                    while (i < line.Length && line[i] >= '0' && line[i] <= '9') i++;

                    if (i == start || !int.TryParse(line.Substring(start, i - start), out int count))
                        continue;

                    hash = Salt(hash, code, count);
                    dict[code] = count;
                }
            }

            CommitCurrent();
            return results;
        }

        public static List<Banlist> LoadAll(string directory)
        {
            var all = new List<Banlist>();
            if (!Directory.Exists(directory))
                return all;

            foreach (string file in Directory.GetFiles(directory, "*lflist*.conf"))
                all.AddRange(LoadFile(file));

            return all;
        }

        private static uint Salt(uint hash, uint code, int count)
        {
            uint rot1 = (code << 18) | (code >> 14);
            uint rot2 = (code << (27 + count)) | (code >> (5 - count));
            return hash ^ rot1 ^ rot2;
        }
    }
}