using System;
using System.IO;
using WindBot.Game;
using YGOSharp.OCGWrapper;

namespace Edosharp.WindBot
{
    public static class WindBotHost
    {
        public static bool IsInitialized { get; private set; }

        public static void Initialize(
            string windBotAssetDir,
            string cdbDir,
            int? seed = null,
            Action<string> onLog = null,
            Action<string> onError = null)
        {
            if (IsInitialized) return;

            global::WindBot.Logger.OnLog = onLog;
            global::WindBot.Logger.OnError = onError;
            global::WindBot.Program.AssetPath = Path.GetFullPath(windBotAssetDir);
            global::WindBot.Program.Rand = seed.HasValue ? new Random(seed.Value) : new Random();

            LoadDatabases(cdbDir);
            DecksManager.Init();
            IsInitialized = true;
        }

        private static void LoadDatabases(string cdbDir)
        {
            string main = Path.Combine(cdbDir, "cards.cdb");
            if (File.Exists(main))
                NamedCardsManager.LoadDatabase(main);

            foreach (var file in Directory.GetFiles(cdbDir, "*.cdb"))
            {
                string name = Path.GetFileName(file);
                if (name.Equals("cards.cdb", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.StartsWith("prerelease-", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("cards-unofficial.cdb", StringComparison.OrdinalIgnoreCase))
                {
                    NamedCardsManager.LoadDatabase(file);
                }
            }
        }
    }
}