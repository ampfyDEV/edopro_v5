using Edosharp.Data;
using Edosharp.Host;
using Edosharp.WindBot;
using UnityEngine;

public class Program : MonoBehaviour
{
    private MatchController _match;
    private WindBotClient _bot0, _bot1;
    private Duelist _d0, _d1;

    void Start()
    {
        CardDatabase.LoadAll(GamePaths.cdbPath);
        WindBotHost.Initialize(GamePaths.windbotPath, GamePaths.cdbPath,
            onLog: msg => Debug.Log($"[WindBot] {msg}"),
            onError: err => Debug.LogError($"[WindBot] {err}"));

        var config = new DuelConfig();
        _bot0 = new WindBotClient(config, deckName: "SkyStriker", botName: "Bot_SkyStriker", opponentName: "Bot_BlueEyes", seat: 0, bestOf: 3, debug: true);
        _bot1 = new WindBotClient(config, deckName: "Blue-Eyes", botName: "Bot_BlueEyes", opponentName: "Bot_SkyStriker", seat: 1, bestOf: 3, debug: false);

        _d0 = new Duelist("Bot_SkyStriker", _bot0, _bot0.Deck);
        _d1 = new Duelist("Bot_BlueEyes", _bot1, _bot1.Deck);
        _match = new MatchController(new DuelTeam(0, new[] { _d0 }), new DuelTeam(1, new[] { _d1 }), config, bestOf: 3);

        if (!_match.ValidateDecks(out var bad, out var res))
        {
            Debug.LogError($"[Match] Deck invalid for {bad.Name}: {res}");
            return;
        }

        _bot0.OnResponse += r => _match.CurrentDuel?.Respond(_d0, r);
        _bot1.OnResponse += r => _match.CurrentDuel?.Respond(_d1, r);
        _bot0.OnSurrender += () => _match.CurrentDuel?.Surrender(_match.Teams[0]);
        _bot1.OnSurrender += () => _match.CurrentDuel?.Surrender(_match.Teams[1]);

        while (_match.State == MatchState.RockPaperScissor)
        {
            _match.SubmitRps(_match.Teams[0], _bot0.PickRps());
            _match.SubmitRps(_match.Teams[1], _bot1.PickRps());
        }

        StartNextGame();
    }

    private void StartNextGame()
    {
        bool goFirst = (_match.TurnChooser.Id == 0 ? _bot0 : _bot1).PickTurnOrder();
        Debug.Log($"[Match] Game {_match.GamesPlayed + 1} | Score {_match.Wins[0]}-{_match.Wins[1]} | Chooser={_match.TurnChooser.ActiveDuelist.Name} goFirst={goFirst}");
        _match.ChooseTurnOrder(_match.TurnChooser, goFirst);
    }

    private void DrainBots()
    {
        while (_bot0.HasPendingMessages) _bot0.Pump();
        while (_bot1.HasPendingMessages) _bot1.Pump();
    }

    void Update()
    {
        if (_match == null) return;

        if (_match.State == MatchState.Dueling)
        {
            for (int i = 0; i < 10 && _match.State == MatchState.Dueling; i++)
            {
                if (!_bot0.Pump() && !_bot1.Pump())
                    break;
            }
        }
        else if (_match.State == MatchState.Sidedecking)
        {
            DrainBots();
            Debug.Log($"[Match] Game {_match.GamesPlayed} ended (Turns: {_match.CurrentDuel?.TurnCount}) | Score {_match.Wins[0]}-{_match.Wins[1]} -> Sidedecking");

            bool ok0 = _match.SubmitSidedeck(_d0, _bot0.GetSidedeck());
            bool ok1 = _match.SubmitSidedeck(_d1, _bot1.GetSidedeck());
            if (!ok0 || !ok1)
            {
                Debug.LogError($"[Match] Sidedeck rejected: ok0={ok0}, ok1={ok1}");
                _match.Dispose();
                _match = null;
                return;
            }

            StartNextGame();
        }
        else if (_match.State == MatchState.Finished)
        {
            DrainBots();
            string winner = _match.MatchWinner != null ? _match.MatchWinner.ActiveDuelist.Name : "Draw";
            Debug.Log($"[Match] Bo3 Finished! Winner: {winner} | Final Score {_match.Wins[0]}-{_match.Wins[1]} | Last Game Turns: {_match.CurrentDuel?.TurnCount}");
            _match.Dispose();
            _match = null;
        }
    }

    void OnDestroy() => _match?.Dispose();
}