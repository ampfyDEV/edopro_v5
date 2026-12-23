using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Edosharp.Data
{
    public static class StringTable
    {
        private static readonly Dictionary<uint, string> _system = new Dictionary<uint, string>();
        private static readonly Dictionary<uint, string> _victory = new Dictionary<uint, string>();
        private static readonly Dictionary<uint, string> _counter = new Dictionary<uint, string>();
        private static readonly Dictionary<uint, string> _setname = new Dictionary<uint, string>();

        public static void Clear()
        {
            _system.Clear();
            _victory.Clear();
            _counter.Clear();
            _setname.Clear();
        }

        public static void Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("strings.conf not found", path);

            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.TrimEnd('\r', '\n');
                if (line.Length < 2 || line[0] != '!')
                    continue;

                int sep1 = line.IndexOf(' ');
                if (sep1 < 0) continue;
                string kind = line.Substring(1, sep1 - 1);

                int sep2 = line.IndexOf(' ', sep1 + 1);
                if (sep2 < 0) continue;
                string idToken = line.Substring(sep1 + 1, sep2 - sep1 - 1);
                string text = line.Substring(sep2 + 1);

                if (kind == "system")
                {
                    if (uint.TryParse(idToken, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id))
                        _system[id] = text;
                }
                else if (TryParseHex(idToken, out uint hexId))
                {
                    switch (kind)
                    {
                        case "victory": _victory[hexId] = text; break;
                        case "counter": _counter[hexId] = text; break;
                        case "setname": _setname[hexId] = text; break;
                    }
                }
            }
        }

        public static string GetSystem(uint id) =>
            _system.TryGetValue(id, out var s) ? s : $"[system:{id}]";

        public static string GetVictory(uint id) =>
            _victory.TryGetValue(id, out var s) ? s : $"[victory:0x{id:X}]";

        public static string GetCounter(uint id) =>
            _counter.TryGetValue(id, out var s) ? s : $"[counter:0x{id:X}]";

        public static string GetSetname(uint id) =>
            _setname.TryGetValue(id, out var s) ? s : $"[setname:0x{id:X}]";

        /// <summary>
        /// Resolves a 64-bit EDOPro v11 description ID (utility.lua: (cardCode << 20) | stringId).
        /// </summary>
        public static string GetDesc(ulong desc)
        {
            uint cardCode = (uint)(desc >> 20);
            uint stringId = (uint)(desc & 0xFFFFF);

            if (cardCode == 0)
                return GetSystem(stringId);

            if (CardDatabase.TryGetCard(cardCode, out var card) &&
                stringId < card.Str.Length &&
                !string.IsNullOrEmpty(card.Str[stringId]))
                return card.Str[stringId];

            return $"[desc:{cardCode}:{stringId}]";
        }

        private static bool TryParseHex(string token, out uint value)
        {
            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                token = token.Substring(2);
            return uint.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }
    }
}