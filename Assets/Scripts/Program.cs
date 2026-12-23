using System.IO;
using Edosharp.Data;
using Edosharp.Host;
using Edosharp.Replay;
using Edosharp.Session;
using Edosharp.WindBot;
using UnityEngine;

public class Program : MonoBehaviour
{
    private OfflineMatchSession _session;

    void Start()
    {
        CardDatabase.LoadAll(GamePaths.cdbPath);
        WindBotHost.Initialize(GamePaths.windbotPath, GamePaths.cdbPath,
            onLog: msg => Debug.Log($"[WindBot] {msg}"),
            onError: err => Debug.LogError($"[WindBot] {err}"));

        var catalog = WindBotCatalog.Load(GamePaths.windbotPath);
        var botA = catalog.FindByDeck("SkyStriker");
        var botB = catalog.FindByDeck("Albaz");
        Debug.Log($"[Catalog] Loaded {catalog.Count} bots | Matchup: {botA} vs {botB}");

        _session = OfflineMatchSession.Create1v1(
            ParticipantSpec.Bot(botA),
            ParticipantSpec.Bot(botB),
            new DuelConfig(),
            bestOf: 3);

        if (!_session.ValidateDecks(out var bad, out var err))
        {
            Debug.LogError($"[Session] Invalid deck for {bad.Name}: {err}");
            return;
        }

        _session.OnRpsResolved += (c0, c1, tie) =>
            Debug.Log($"[Session] RPS: {c0} vs {c1} {(tie ? "(tie)" : "")}");

        _session.OnStateChanged += state =>
        {
            var m = _session.Match;
            Debug.Log($"[Session] State -> {state} | Score {m.Wins[0]}-{m.Wins[1]} | Games={m.GamesPlayed}");
            if (state == MatchState.Finished)
            {
                var replay = _session.CurrentDuel.Replay;
                string path = Path.Combine(GamePaths.replayPath, "last_test.yrpX");
                replay.Save(path);

                var loaded = DuelReplay.Load(path);
                var player = new ReplayPlayer(loaded);
                player.DrainAll();

                var sim = ReplayPlayer.SimulateYrp1(loaded);
                Debug.Log($"[Replay] Saved {new FileInfo(path).Length} bytes | " +
                          $"Streamed: Turns={player.CurrentTurn} LP={player.State.Players[0].Lp} vs {player.State.Players[1].Lp} Msgs={loaded.Messages.Count} | " +
                          $"YRP1 Sim: Ok={sim.Ok} Turns={sim.Turns} WinnerCoreTeam={sim.Winner} Responses={sim.ResponsesConsumed}/{sim.TotalResponses}");
            }
        };

        _session.Start();
    }

    void Update()
    {
        if (_session == null || _session.State == MatchState.Finished) return;
        _session.Tick(maxLocalEvents: 10, maxBotSteps: 10);
    }

    void OnDestroy() => _session?.Dispose();
}