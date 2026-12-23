using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Edosharp.Core.Enums;
using Edosharp.Data;

namespace Edosharp.Host
{
    public enum MatchState
    {
        RockPaperScissor,
        ChoosingTurn,
        Dueling,
        Sidedecking,
        Finished
    }

    public enum RpsChoice : byte
    {
        None = 0,
        Scissors = 1,
        Rock = 2,
        Paper = 3
    }

    public sealed class MatchController : IDisposable
    {
        private const uint ScopeLegend = 0x400;

        private readonly DuelConfig _baseConfig;
        private readonly Random _seedRng; // non-null only when a fixed seed is passed
        private readonly RpsChoice[] _rpsChoices = new RpsChoice[2];
        private readonly HashSet<Duelist> _sidedecked = new HashSet<Duelist>();

        public DuelTeam[] Teams { get; }                // stable [0] and [1] across all games
        public int BestOf { get; }                      // 1 = Single, 3 = Match
        public int NeededWins => (BestOf / 2) + (BestOf & 1);
        public int[] Wins { get; } = new int[2];
        public int GamesPlayed { get; private set; }

        public MatchState State { get; private set; } = MatchState.RockPaperScissor;
        public DuelTeam TurnChooser { get; private set; }
        public DuelTeam MatchWinner { get; private set; }
        public DuelProcessor CurrentDuel { get; private set; }

        public MatchController(DuelTeam team0, DuelTeam team1, DuelConfig config = null, int bestOf = 3, int? seed = null)
        {
            Teams = new[] { team0, team1 };
            _baseConfig = NormalizeConfig(config ?? new DuelConfig(), team0, team1);
            BestOf = Math.Max(1, bestOf);
            _seedRng = seed.HasValue ? new Random(seed.Value) : null;
        }

        private static DuelConfig NormalizeConfig(DuelConfig src, DuelTeam team0, DuelTeam team1)
        {
            bool is1v1 = team0.Duelists.Length == 1 && team1.Duelists.Length == 1;
            DuelFlag flags = src.Flags;
            if (is1v1)
                flags &= ~DuelFlag.Relay;
            if (src.DontShuffle)
                flags |= DuelFlag.PseudoShuffle;

            bool isRelay = (flags & DuelFlag.Relay) != 0;
            uint lp = src.StartingLP;
            if (lp == 0)
                lp = (is1v1 || isRelay)
                    ? 8000u
                    : (uint)Math.Max(team0.Duelists.Length, team1.Duelists.Length) * 8000u;

            return new DuelConfig
            {
                StartingLP = lp,
                StartingDraw = src.StartingDraw,
                DrawPerTurn = src.DrawPerTurn,
                Flags = flags,
                DontShuffle = src.DontShuffle,
                Seed = src.Seed,
                ExtraRules = src.ExtraRules,
                AllowedCards = src.AllowedCards,
                ForbiddenTypes = src.ForbiddenTypes,
                Limits = src.Limits ?? DeckLimits.Standard,
                Banlist = src.Banlist,
                DontCheckDeckContent = src.DontCheckDeckContent,
            };
        }

        public bool StartRematch()
        {
            if (State != MatchState.Finished) return false;
            DisposeCurrentDuel();
            Wins[0] = 0;
            Wins[1] = 0;
            GamesPlayed = 0;
            TurnChooser = MatchWinner != null ? Teams[1 - MatchWinner.Id] : Teams[0];
            MatchWinner = null;
            foreach (var team in Teams)
                foreach (var d in team.Duelists)
                    d.Deck = d.OriginalDeck;
            State = MatchState.ChoosingTurn;
            _sidedecked.Clear();
            return true;
        }


        public bool SubmitRps(DuelTeam team, RpsChoice choice)
        {
            if (State != MatchState.RockPaperScissor) return false;
            if (choice < RpsChoice.Scissors || choice > RpsChoice.Paper) return false;
            if (team != Teams[0] && team != Teams[1]) return false;

            _rpsChoices[team.Id] = choice;
            if (_rpsChoices[0] == RpsChoice.None || _rpsChoices[1] == RpsChoice.None)
                return true;

            if (_rpsChoices[0] == _rpsChoices[1])
            {
                _rpsChoices[0] = _rpsChoices[1] = RpsChoice.None;
                return true;
            }

            bool team1Wins =
                (_rpsChoices[1] == RpsChoice.Rock && _rpsChoices[0] == RpsChoice.Scissors) ||
                (_rpsChoices[1] == RpsChoice.Paper && _rpsChoices[0] == RpsChoice.Rock) ||
                (_rpsChoices[1] == RpsChoice.Scissors && _rpsChoices[0] == RpsChoice.Paper);

            TurnChooser = Teams[team1Wins ? 1 : 0];
            State = MatchState.ChoosingTurn;
            return true;
        }


        public void FlipCoinForTurnChooser()
        {
            if (State != MatchState.RockPaperScissor) return;
            int pick = _seedRng != null ? _seedRng.Next(2) : (int)(NextUInt64() & 1);
            TurnChooser = Teams[pick];
            State = MatchState.ChoosingTurn;
        }

        public bool ChooseTurnOrder(DuelTeam chooser, bool goFirst)
        {
            if (State != MatchState.ChoosingTurn || chooser != TurnChooser)
                return false;

            DuelTeam first = goFirst ? chooser : Teams[1 - chooser.Id];
            DuelTeam second = goFirst ? Teams[1 - chooser.Id] : chooser;

            DisposeCurrentDuel();
            CurrentDuel = new DuelProcessor(new[] { first, second }, NextGameConfig());
            CurrentDuel.OnFinished += OnDuelFinished;

            State = MatchState.Dueling;
            CurrentDuel.Start();
            return true;
        }


        private void OnDuelFinished(DuelProcessor duel)
        {
            duel.OnFinished -= OnDuelFinished;
            GamesPlayed++;

            if (duel.Winner != null)
            {
                int w = duel.Winner.Id;
                Wins[w] += duel.MatchKillReason.HasValue ? NeededWins : 1;
                if (Wins[w] >= NeededWins)
                {
                    MatchWinner = Teams[w];
                    State = MatchState.Finished;
                    return;
                }
            }

            if (BestOf <= 1)
            {
                MatchWinner = duel.Winner;
                State = MatchState.Finished;
                return;
            }

            TurnChooser = duel.Winner != null ? Teams[1 - duel.Winner.Id] : Teams[0];
            _sidedecked.Clear();
            State = MatchState.Sidedecking;
        }


        public bool SubmitSidedeck(Duelist duelist, Deck sidedDeck)
        {
            if (State != MatchState.Sidedecking || _sidedecked.Contains(duelist)) return false;
            if (!IsParticipant(duelist)) return false;
            if (!IsValidSidedeck(duelist.OriginalDeck, sidedDeck)) return false;

            duelist.Deck = sidedDeck;
            _sidedecked.Add(duelist);

            int totalDuelists = Teams[0].Duelists.Length + Teams[1].Duelists.Length;
            if (_sidedecked.Count == totalDuelists)
                State = MatchState.ChoosingTurn;

            return true;
        }

        public static bool IsValidSidedeck(Deck original, Deck sided)
        {
            var (oldMonL, oldSplL, oldTrpL) = CountLegends(original);
            var (newMonL, newSplL, newTrpL) = CountLegends(sided);
            if (newMonL > Math.Max(oldMonL, 1) ||
                newSplL > Math.Max(oldSplL, 1) ||
                newTrpL > Math.Max(oldTrpL, 1))
                return false;

            int oldSkills = CountSkills(original.Main);
            int newSkills = CountSkills(sided.Main);
            if (newSkills > Math.Max(oldSkills, 1))
                return false;

            if ((original.Main.Count - oldSkills) != (sided.Main.Count - newSkills))
                return false;
            if (original.Extra.Count != sided.Extra.Count)
                return false;

            var origCounts = CountCodes(original);
            var sideCounts = CountCodes(sided);
            if (origCounts.Count != sideCounts.Count)
                return false;

            foreach (var kv in origCounts)
                if (!sideCounts.TryGetValue(kv.Key, out int n) || n != kv.Value)
                    return false;

            return true;
        }

        private static Dictionary<uint, int> CountCodes(Deck deck)
        {
            var counts = new Dictionary<uint, int>();
            void Add(List<uint> pile)
            {
                foreach (var code in pile)
                    counts[code] = counts.TryGetValue(code, out int n) ? n + 1 : 1;
            }
            Add(deck.Main);
            Add(deck.Extra);
            Add(deck.Side);
            return counts;
        }

        private static int CountSkills(List<uint> pile)
        {
            int count = 0;
            foreach (uint code in pile)
                if (CardDatabase.TryGetCard(code, out var card) && card.HasType(CardType.Skill))
                    count++;
            return count;
        }

        private static (int monsters, int spells, int traps) CountLegends(Deck deck)
        {
            int m = 0, s = 0, t = 0;
            void Count(List<uint> pile)
            {
                foreach (uint code in pile)
                {
                    if (!CardDatabase.TryGetCard(code, out var card) || (card.Ot & ScopeLegend) == 0)
                        continue;
                    if (card.HasType(CardType.Monster)) m++;
                    if (card.HasType(CardType.Spell)) s++;
                    if (card.HasType(CardType.Trap)) t++;
                }
            }
            Count(deck.Main);
            Count(deck.Extra);
            return (m, s, t);
        }

        private bool IsParticipant(Duelist d) =>
            Teams[0].Duelists.Contains(d) || Teams[1].Duelists.Contains(d);

        private DuelConfig NextGameConfig() => new DuelConfig
        {
            StartingLP = _baseConfig.StartingLP,
            StartingDraw = _baseConfig.StartingDraw,
            DrawPerTurn = _baseConfig.DrawPerTurn,
            Flags = _baseConfig.Flags,
            DontShuffle = _baseConfig.DontShuffle,
            Seed = NextUInt64(),
            ExtraRules = _baseConfig.ExtraRules,
            AllowedCards = _baseConfig.AllowedCards,
            ForbiddenTypes = _baseConfig.ForbiddenTypes,
            Limits = _baseConfig.Limits ?? DeckLimits.Standard,
            Banlist = _baseConfig.Banlist,
            DontCheckDeckContent = _baseConfig.DontCheckDeckContent,
        };

        private ulong NextUInt64()
        {
            Span<byte> buf = stackalloc byte[8];
            if (_seedRng != null)
            {
                byte[] tmp = new byte[8];
                _seedRng.NextBytes(tmp);
                return BitConverter.ToUInt64(tmp, 0);
            }
            RandomNumberGenerator.Fill(buf);
            return BitConverter.ToUInt64(buf);
        }

        private void DisposeCurrentDuel()
        {
            if (CurrentDuel == null) return;
            CurrentDuel.OnFinished -= OnDuelFinished;
            CurrentDuel.Dispose();
            CurrentDuel = null;
        }

        public bool ValidateDecks(out Duelist failedDuelist, out DeckValidationResult result)
        {
            foreach (var team in Teams)
            {
                foreach (var duelist in team.Duelists)
                {
                    var normalized = DeckValidator.Normalize(duelist.Deck, _baseConfig.Flags, out uint unknown);
                    if (unknown != 0)
                    {
                        failedDuelist = duelist;
                        result = new DeckValidationResult(DeckErrorType.CardUnknown, unknown);
                        return false;
                    }

                    var check = DeckValidator.Validate(
                        normalized,
                        _baseConfig.Limits,
                        _baseConfig.AllowedCards,
                        _baseConfig.ForbiddenTypes,
                        _baseConfig.Banlist,
                        _baseConfig.DontCheckDeckContent);

                    if (!check.IsValid)
                    {
                        failedDuelist = duelist;
                        result = check;
                        return false;
                    }

                    duelist.OriginalDeck = normalized;
                    duelist.Deck = normalized;
                }
            }

            failedDuelist = null;
            result = DeckValidationResult.Ok;
            return true;
        }

        public void Dispose() => DisposeCurrentDuel();
    }
}