using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace Edosharp.WindBot
{
    [DataContract]
    public sealed class WindBotEntry
    {
        [DataMember(Name = "name")]
        public string Name { get; set; }

        [DataMember(Name = "deck")]
        public string Deck { get; set; }

        [DataMember(Name = "difficulty")]
        public int Difficulty { get; set; }

        [DataMember(Name = "masterRules")]
        public int[] MasterRules { get; set; }

        public bool SupportsMasterRule(int rule) =>
            MasterRules != null && Array.IndexOf(MasterRules, rule) >= 0;

        public override string ToString() => $"{Name} ({Deck}, diff {Difficulty})";
    }

    public sealed class WindBotCatalog
    {
        private readonly WindBotEntry[] _entries;

        public IReadOnlyList<WindBotEntry> All => _entries;
        public int Count => _entries.Length;

        private WindBotCatalog(WindBotEntry[] entries)
        {
            _entries = entries ?? Array.Empty<WindBotEntry>();
        }

        public static WindBotCatalog Load(string windBotDir)
        {
            string path = Path.Combine(windBotDir, "bots.json");
            if (!File.Exists(path))
                throw new FileNotFoundException("WindBot bots.json not found", path);

            var serializer = new DataContractJsonSerializer(typeof(WindBotEntry[]));
            using var fs = File.OpenRead(path);
            var entries = (WindBotEntry[])serializer.ReadObject(fs);
            return new WindBotCatalog(entries);
        }

        public WindBotEntry FindByDeck(string deck) =>
            _entries.FirstOrDefault(e => string.Equals(e.Deck, deck, StringComparison.OrdinalIgnoreCase));

        public WindBotEntry FindByName(string name) =>
            _entries.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));

        public List<WindBotEntry> ForMasterRule(int masterRule) =>
            _entries.Where(e => e.SupportsMasterRule(masterRule)).ToList();

        public WindBotEntry PickRandom(int? masterRule = null, int? maxDifficulty = null, Random rng = null)
        {
            var pool = _entries.Where(e =>
                (!masterRule.HasValue || e.SupportsMasterRule(masterRule.Value)) &&
                (!maxDifficulty.HasValue || e.Difficulty <= maxDifficulty.Value)).ToList();

            if (pool.Count == 0) return null;
            rng ??= new Random();
            return pool[rng.Next(pool.Count)];
        }
    }
}