using System;
using System.Collections.Generic;
using Edosharp.Client;
using Edosharp.Data;
using Edosharp.Host;
using Edosharp.Messages;
using Edosharp.WindBot;

namespace Edosharp.Session
{
    public sealed class ParticipantSpec
    {
        public string Name { get; }
        public bool IsBot { get; }
        public Deck HumanDeck { get; }
        public string BotDeckName { get; }
        public string BotDeckFile { get; }
        public string BotDialog { get; }
        public bool BotDebug { get; }
        public bool BotChat { get; }

        private ParticipantSpec(
            string name, bool isBot, Deck humanDeck,
            string botDeckName, string botDeckFile, string botDialog, bool botDebug, bool botChat)
        {
            Name = name;
            IsBot = isBot;
            HumanDeck = humanDeck;
            BotDeckName = botDeckName;
            BotDeckFile = botDeckFile;
            BotDialog = botDialog;
            BotDebug = botDebug;
            BotChat = botChat;
        }

        public static ParticipantSpec Human(string name, Deck deck) =>
            new ParticipantSpec(name, false, deck ?? throw new ArgumentNullException(nameof(deck)),
                null, null, null, false, false);

        public static ParticipantSpec Bot(
            string name,
            string deckName,
            string deckFile = null,
            string dialog = "default",
            bool debug = false,
            bool chat = false) =>
            new ParticipantSpec(name, true, null, deckName, deckFile, dialog, debug, chat);

        public static ParticipantSpec Bot(WindBotEntry entry, bool debug = false, bool chat = false) =>
            Bot(entry.Name, entry.Deck, null, "default", debug, chat);
    }

    public sealed class OfflineMatchSession : IDisposable
    {
        private readonly List<(Duelist duelist, DuelTeam team, LocalDuelClient client)> _locals = new();
        private readonly List<(Duelist duelist, DuelTeam team, WindBotClient bot)> _bots = new();
        private readonly Dictionary<Duelist, WindBotClient> _botByDuelist = new();
        private readonly Dictionary<Duelist, LocalDuelClient> _localByDuelist = new();
        private readonly HashSet<Duelist> _sidedeckSubmitted = new();

        private MatchState _lastNotifiedState;
        private bool _started;
        private bool _botsSidedeckedThisBreak;

        public MatchController Match { get; }
        public DuelConfig Config { get; }
        public MatchState State => Match.State;
        public DuelProcessor CurrentDuel => Match.CurrentDuel;

        public Duelist PrimaryLocalDuelist => _locals.Count > 0 ? _locals[0].duelist : null;
        public DuelTeam PrimaryLocalTeam => _locals.Count > 0 ? _locals[0].team : null;
        public LocalDuelClient PrimaryLocalClient => _locals.Count > 0 ? _locals[0].client : null;

        public ChainTimingMode ChainTimingMode { get; set; } = ChainTimingMode.Smart;
        public bool AutoChainOrder { get; set; } = true;
        public bool PauseBotsWhileLocalQueued { get; set; } = true;

        public bool IsWaitingForHumanRps =>
            _started && State == MatchState.RockPaperScissor && _locals.Count > 0;

        public bool IsWaitingForHumanTurnChoice =>
            _started && State == MatchState.ChoosingTurn &&
            Match.TurnChooser != null && !IsBot(Match.TurnChooser.Duelists[0]);

        public bool IsWaitingForHumanSidedeck =>
            _started && State == MatchState.Sidedecking &&
            _locals.Exists(l => !_sidedeckSubmitted.Contains(l.duelist));

        public event Action<MatchState> OnStateChanged;
        public event Action<RpsChoice, RpsChoice, bool> OnRpsResolved; // (team0, team1, isTie)
        public event Action<Duelist, DuelEvent> OnLocalEvent;
        public event Action<Duelist, DuelPrompt> OnLocalPrompt;
        public event Action<Duelist, string> OnBotChat;

        public OfflineMatchSession(
            ParticipantSpec[] team0Specs,
            ParticipantSpec[] team1Specs,
            DuelConfig config = null,
            int bestOf = 1,
            int? seed = null)
        {
            if (team0Specs == null || team0Specs.Length == 0) throw new ArgumentException("Team 0 needs at least 1 participant.");
            if (team1Specs == null || team1Specs.Length == 0) throw new ArgumentException("Team 1 needs at least 1 participant.");

            Config = config ?? new DuelConfig();
            string t0Lead = team0Specs[0].Name;
            string t1Lead = team1Specs[0].Name;

            var t0Duelists = BuildTeam(team0Specs, 0, team0Specs.Length, team1Specs.Length, bestOf, t1Lead);
            var t1Duelists = BuildTeam(team1Specs, 1, team0Specs.Length, team1Specs.Length, bestOf, t0Lead);

            var team0 = new DuelTeam(0, t0Duelists);
            var team1 = new DuelTeam(1, t1Duelists);

            RegisterTeamLinks(team0);
            RegisterTeamLinks(team1);

            Match = new MatchController(team0, team1, Config, bestOf, seed);
            _lastNotifiedState = Match.State;
        }

        public static OfflineMatchSession Create1v1(
            ParticipantSpec player0,
            ParticipantSpec player1,
            DuelConfig config = null,
            int bestOf = 1,
            int? seed = null) =>
            new OfflineMatchSession(new[] { player0 }, new[] { player1 }, config, bestOf, seed);

        private Duelist[] BuildTeam(
            ParticipantSpec[] specs, int teamId, int t0Count, int t1Count, int bestOf, string oppName)
        {
            var duelists = new Duelist[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var spec = specs[i];
                byte seat = (byte)(teamId == 0 ? i : t0Count + i);

                if (spec.IsBot)
                {
                    var bot = new WindBotClient(
                        Config,
                        deckName: spec.BotDeckName,
                        botName: spec.Name,
                        opponentName: oppName,
                        seat: seat,
                        bestOf: bestOf,
                        deckFile: spec.BotDeckFile,
                        dialog: spec.BotDialog,
                        debug: spec.BotDebug,
                        chat: spec.BotChat,
                        team0Count: t0Count,
                        team1Count: t1Count);

                    var d = new Duelist(spec.Name, bot, bot.Deck);
                    duelists[i] = d;
                    _botByDuelist[d] = bot;
                }
                else
                {
                    var local = new LocalDuelClient();
                    var d = new Duelist(spec.Name, local, spec.HumanDeck);
                    duelists[i] = d;
                    _localByDuelist[d] = local;
                }
            }
            return duelists;
        }

        private void RegisterTeamLinks(DuelTeam team)
        {
            foreach (var d in team.Duelists)
            {
                if (_botByDuelist.TryGetValue(d, out var bot))
                {
                    _bots.Add((d, team, bot));
                    bot.OnResponse += r => Match.CurrentDuel?.Respond(d, r);
                    bot.OnSurrender += () => Match.CurrentDuel?.Surrender(team);
                    bot.OnChat += msg => OnBotChat?.Invoke(d, msg);
                }
                else if (_localByDuelist.TryGetValue(d, out var local))
                {
                    _locals.Add((d, team, local));
                    local.OnEvent += ev => OnLocalEvent?.Invoke(d, ev);
                    local.OnPrompt += prompt => HandleLocalPrompt(d, local, prompt);
                }
            }
        }

        public bool ValidateDecks(out Duelist failedDuelist, out DeckValidationResult result) =>
            Match.ValidateDecks(out failedDuelist, out result);

        public void Start()
        {
            if (_started) return;
            _started = true;

            bool t0Bot = IsBot(Match.Teams[0].Duelists[0]);
            bool t1Bot = IsBot(Match.Teams[1].Duelists[0]);

            if (t0Bot && t1Bot)
            {
                while (State == MatchState.RockPaperScissor)
                {
                    var c0 = _botByDuelist[Match.Teams[0].Duelists[0]].PickRps();
                    var c1 = _botByDuelist[Match.Teams[1].Duelists[0]].PickRps();
                    Match.SubmitRps(Match.Teams[0], c0);
                    Match.SubmitRps(Match.Teams[1], c1);
                    OnRpsResolved?.Invoke(c0, c1, State == MatchState.RockPaperScissor);
                }
            }

            OnStateChanged?.Invoke(State);
            _lastNotifiedState = State;
            DriveAutoTransitions();
        }

        public bool SubmitHumanRps(RpsChoice choice) =>
            PrimaryLocalTeam != null && SubmitHumanRps(PrimaryLocalTeam, choice);

        public bool SubmitHumanRps(DuelTeam team, RpsChoice choice)
        {
            if (State != MatchState.RockPaperScissor) return false;
            if (!Match.SubmitRps(team, choice)) return false;

            var other = Match.Teams[1 - team.Id];
            if (IsBot(other.Duelists[0]))
            {
                var botChoice = _botByDuelist[other.Duelists[0]].PickRps();
                Match.SubmitRps(other, botChoice);

                var c0 = team.Id == 0 ? choice : botChoice;
                var c1 = team.Id == 1 ? choice : botChoice;
                OnRpsResolved?.Invoke(c0, c1, State == MatchState.RockPaperScissor);
            }

            SyncState();
            return true;
        }

        public bool SubmitHumanTurnOrder(bool goFirst) =>
            Match.TurnChooser != null && SubmitHumanTurnOrder(Match.TurnChooser, goFirst);

        public bool SubmitHumanTurnOrder(DuelTeam chooser, bool goFirst)
        {
            if (State != MatchState.ChoosingTurn) return false;
            if (!Match.ChooseTurnOrder(chooser, goFirst)) return false;
            SyncState();
            return true;
        }

        public void SubmitResponse(byte[] response)
        {
            if (PrimaryLocalDuelist != null)
                SubmitResponse(PrimaryLocalDuelist, response);
        }

        public void SubmitResponse(Duelist duelist, byte[] response)
        {
            if (_localByDuelist.TryGetValue(duelist, out var local))
                local.State.ClearPrompt();

            Match.CurrentDuel?.Respond(duelist, response);
            SyncState();
        }

        public bool SubmitHumanSidedeck(Deck sidedDeck) =>
            PrimaryLocalDuelist != null && SubmitHumanSidedeck(PrimaryLocalDuelist, sidedDeck);

        public bool SubmitHumanSidedeck(Duelist duelist, Deck sidedDeck)
        {
            if (State != MatchState.Sidedecking) return false;
            if (!Match.SubmitSidedeck(duelist, sidedDeck)) return false;
            _sidedeckSubmitted.Add(duelist);
            SyncState();
            return true;
        }

        public void Surrender(DuelTeam team = null)
        {
            team ??= PrimaryLocalTeam;
            if (team == null) return;
            Match.CurrentDuel?.Surrender(team);
            SyncState();
        }

        public bool StartRematch()
        {
            if (!Match.StartRematch()) return false;
            _sidedeckSubmitted.Clear();
            _botsSidedeckedThisBreak = false;
            SyncState();
            return true;
        }

        /// <summary>
        /// Single-threaded frame step. Processes up to maxLocalEvents per human client and up to maxBotSteps bot actions.
        /// </summary>
        public bool Tick(int maxLocalEvents = 1, int maxBotSteps = 1)
        {
            if (!_started) return false;
            bool didWork = false;

            // Always drain local clients (even after duel ends so UI sees MSG_WIN)
            bool anyLocalQueued = false;
            foreach (var l in _locals)
            {
                for (int i = 0; i < maxLocalEvents && l.client.PendingCount > 0; i++)
                {
                    if (l.client.StepOne())
                        didWork = true;
                    if (l.client.State.PendingPrompt != null)
                        break; // pause local queue while waiting for human input
                }
                if (l.client.PendingCount > 0)
                    anyLocalQueued = true;
            }

            if (State == MatchState.Dueling && (!PauseBotsWhileLocalQueued || !anyLocalQueued))
            {
                for (int step = 0; step < maxBotSteps && State == MatchState.Dueling; step++)
                {
                    bool botStepped = false;
                    foreach (var b in _bots)
                    {
                        if (b.bot.Pump())
                        {
                            botStepped = true;
                            didWork = true;
                            break;
                        }
                    }
                    if (!botStepped) break;
                }
            }

            SyncState();
            return didWork;
        }

        private void HandleLocalPrompt(Duelist duelist, LocalDuelClient local, DuelPrompt prompt)
        {
            if (prompt is SelectChainPrompt cp &&
                ChainTiming.TryGetAutoResponse(cp, ChainTimingMode, AutoChainOrder, out var autoResp))
            {
                local.State.ClearPrompt();
                Match.CurrentDuel?.Respond(duelist, autoResp);
                return;
            }

            OnLocalPrompt?.Invoke(duelist, prompt);
        }

        private void SyncState()
        {
            if (State != _lastNotifiedState)
            {
                _lastNotifiedState = State;
                if (State != MatchState.Sidedecking)
                {
                    _sidedeckSubmitted.Clear();
                    _botsSidedeckedThisBreak = false;
                }
                if (State == MatchState.Finished)
                    DrainBots();

                OnStateChanged?.Invoke(State);
            }

            DriveAutoTransitions();
        }

        private void DriveAutoTransitions()
        {
            if (State == MatchState.Sidedecking && !_botsSidedeckedThisBreak)
            {
                _botsSidedeckedThisBreak = true;
                DrainBots();
                foreach (var b in _bots)
                {
                    var deck = b.bot.GetSidedeck();
                    if (Match.SubmitSidedeck(b.duelist, deck))
                        _sidedeckSubmitted.Add(b.duelist);
                }

                if (State != _lastNotifiedState)
                {
                    SyncState();
                    return;
                }
            }

            if (State == MatchState.ChoosingTurn &&
                Match.TurnChooser != null &&
                IsBot(Match.TurnChooser.Duelists[0]))
            {
                bool goFirst = _botByDuelist[Match.TurnChooser.Duelists[0]].PickTurnOrder();
                Match.ChooseTurnOrder(Match.TurnChooser, goFirst);
                SyncState();
            }
        }

        private void DrainBots()
        {
            foreach (var b in _bots)
                while (b.bot.HasPendingMessages)
                    b.bot.Pump();
        }

        private bool IsBot(Duelist d) => _botByDuelist.ContainsKey(d);

        public void Dispose() => Match?.Dispose();
    }
}