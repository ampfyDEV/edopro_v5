using System.Collections.Generic;
using System.IO;
using Mono.Data.Sqlite;
namespace Edosharp.Data
{
    public static class CardDatabase
    {
        private const string Select =
                  "SELECT datas.id,datas.ot,datas.alias,datas.setcode,datas.type,datas.atk,datas.def," +
                  "datas.level,datas.race,datas.attribute,datas.category," +
                  "texts.id,texts.name,texts.desc," +
                  "texts.str1,texts.str2,texts.str3,texts.str4,texts.str5,texts.str6,texts.str7,texts.str8," +
                  "texts.str9,texts.str10,texts.str11,texts.str12,texts.str13,texts.str14,texts.str15,texts.str16 " +
                  "FROM datas,texts WHERE datas.id=texts.id;";
        private static readonly Dictionary<uint, Card> _cards = new();
        public static IEnumerable<Card> AllCards => _cards.Values;
        public static int Count => _cards.Count;
        public static bool TryGetCard(uint id, out Card card) => _cards.TryGetValue(id, out card);

        public static void Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("cdb not found", path);
            using SqliteConnection conn = new("Data Source=" + path);
            conn.Open();

            using var command = new SqliteCommand(Select, conn);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                var card = new Card(reader);
                _cards[card.Id] = card;
            }
        }

        public static void LoadAll(string cdbDir)
        {
            var main = Path.Combine(cdbDir, "cards.cdb");
            if (File.Exists(main)) Load(main);

            foreach (var file in Directory.GetFiles(cdbDir, "*.cdb"))
            {
                var name = Path.GetFileName(file);
                if (name.Equals("cards.cdb", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (name.StartsWith("prerelease-", System.StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("cards-unofficial.cdb", System.StringComparison.OrdinalIgnoreCase))
                    Load(file);
            }
        }
    }
}