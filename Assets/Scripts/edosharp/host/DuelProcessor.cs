using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Edosharp.Core;
using Edosharp.Core.Enums;
using Edosharp.Core.Structs;
using Edosharp.Data;
using Edosharp.Messages;
using Edosharp.Replay;

namespace Edosharp.Host
{
    public sealed class DuelConfig
    {
        public uint StartingLP { get; set; } = 8000;
        public uint StartingDraw { get; set; } = 5;
        public uint DrawPerTurn { get; set; } = 1;
        public DuelFlag Flags { get; set; } = DuelFlag.ModeMR5;
        public ExtraRule ExtraRules { get; set; } = ExtraRule.None;
        public AllowedCards AllowedCards { get; set; } = AllowedCards.Any;
        public CardType ForbiddenTypes { get; set; } = 0;
        public DeckLimits Limits { get; set; } = DeckLimits.Standard;
        public Banlist Banlist { get; set; } = null;
        public bool DontCheckDeckContent { get; set; } = false;
        public bool DontShuffle { get; set; } = false;
        public ulong? Seed { get; set; } = null;

        public bool IsRelay => (Flags & DuelFlag.Relay) != 0;
    }

    public sealed class DuelProcessor : IDisposable
    {
        private readonly OCG_Duel _duel;
        private readonly DuelTeam[] _teams;
        private readonly DuelConfig _config;

        private readonly int[] _retryCount = new int[2];
        private byte _waitingTeam;
        private byte[] _lastHint;
        private byte[] _lastRequest;

        public bool IsFinished { get; private set; }
        public bool IsWaiting { get; private set; }
        public Duelist WaitingDuelist { get; private set; }
        public DuelTeam Winner { get; private set; } // null = draw (when IsFinished)
        public uint TurnCount { get; private set; }
        public uint? MatchKillReason { get; private set; }

        public DuelReplay Replay { get; private set; }

        public event Action<DuelProcessor> OnFinished;

        public DuelProcessor(DuelTeam[] teams, DuelConfig config = null)
        {
            _teams = teams ?? throw new ArgumentNullException(nameof(teams));
            _config = config ?? new DuelConfig();

            var player = new OCG_Player
            {
                startingLP = _config.StartingLP,
                startingDrawCount = _config.StartingDraw,
                drawCountPerTurn = _config.DrawPerTurn
            };

            _duel = new OCG_Duel(player, player, _config.Flags, _config.Seed);

            try
            {
                var rng = _config.Seed.HasValue
                    ? new Random(unchecked((int)_config.Seed.Value))
                    : new Random();
                var extraCards = AddExtraRuleCards();
                Replay = new DuelReplay(
                    (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    _duel.Seed,
                    _config.StartingLP,
                    _config.StartingDraw,
                    _config.DrawPerTurn,
                    _config.Flags,
                    extraCards);
                LoadDecks(rng);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose() => _duel.Dispose();

        private void LoadDecks(Random rng)
        {
            for (byte coreTeam = 0; coreTeam < 2; coreTeam++)
            {
                var team = _teams[coreTeam];

                bool isGoingSecondTag = coreTeam == 1 && !_config.IsRelay && team.Duelists.Length > 1;
                team.SetActiveDuelist(isGoingSecondTag ? team.Duelists.Length - 1 : 0);
                int duelistOffset = isGoingSecondTag ? 1 : 0;

                for (int slot = 0; slot < team.Duelists.Length; slot++)
                {
                    byte duelistIdx = (byte)((slot + duelistOffset) % team.Duelists.Length);
                    var deck = team.Duelists[slot].Deck;
                    var main = deck.ShuffleOrReverse(shuffle: !_config.DontShuffle, rng: rng);
                    AddDeck(coreTeam, duelistIdx, main, deck.Extra);
                    Replay?.AddDuelist(coreTeam, duelistIdx, team.Duelists[slot].Name, main, deck.Extra);
                }
            }
        }

        private void AddDeck(byte team, byte duelist, List<uint> main, List<uint> extra)
        {
            var info = new OCG_NewCardInfo
            {
                team = team,
                duelist = duelist,
                con = team,
                loc = (uint)CardLocation.Deck,
                seq = 0,
                pos = (uint)CardPosition.FaceDownDefence
            };

            foreach (uint code in main)
            {
                info.code = code;
                _duel.AddCard(in info);
            }

            info.loc = (uint)CardLocation.Extra;
            foreach (uint code in extra)
            {
                info.code = code;
                _duel.AddCard(in info);
            }
        }

        public void Start()
        {
            _duel.Start();

            ushort deck0 = (ushort)_duel.QueryCount(0, CardLocation.Deck);
            ushort extra0 = (ushort)_duel.QueryCount(0, CardLocation.Extra);
            ushort deck1 = (ushort)_duel.QueryCount(1, CardLocation.Deck);
            ushort extra1 = (ushort)_duel.QueryCount(1, CardLocation.Extra);

            uint lp = _config.StartingLP;
            var startMsg0 = DuelMessage.Start(0, lp, lp, deck0, extra0, deck1, extra1);
            Replay?.RecordMessage(startMsg0);
            _teams[0].SendToTeam(startMsg0);
            _teams[1].SendToTeam(DuelMessage.Start(1, lp, lp, deck0, extra0, deck1, extra1));

            RecordInitialDecks();
            SendExtraDecks();
            Process();
        }

        private void SendExtraDecks()
        {
            for (byte team = 0; team < 2; team++)
            {
                var info = new OCG_QueryInfo
                {
                    flags = CardQuery.FlagsExtra,
                    con = team,
                    loc = (uint)CardLocation.Extra,
                    seq = 0,
                    overlay_seq = 0
                };
                byte[] buf = _duel.QueryLocation(in info);
                var msg = DuelMessage.UpdateData(team, CardLocation.Extra, buf);
                Replay?.RecordMessage(msg);
                _teams[team].SendToTeam(msg);
            }
        }
        private void RecordInitialDecks()
        {
            if (Replay == null) return;
            for (byte team = 0; team < 2; team++)
            {
                var info = new OCG_QueryInfo { flags = CardQuery.FlagsDeck, con = team, loc = (uint)CardLocation.Deck };
                Replay.RecordMessage(DuelMessage.UpdateData(team, CardLocation.Deck, _duel.QueryLocation(in info)));
            }
        }

        private List<uint> AddExtraRuleCards()
        {
            var extraCards = ExtraRuleCards.GetCardCodes(_config.ExtraRules);
            if (extraCards.Count == 0) return extraCards;

            var info = new OCG_NewCardInfo
            {
                team = 0,
                duelist = 0,
                con = 0,
                loc = 0,
                seq = 0,
                pos = (uint)CardPosition.FaceDownDefence
            };

            foreach (uint code in extraCards)
            {
                info.code = code;
                _duel.AddCard(in info);
            }

            return extraCards;
        }

        public void Respond(Duelist sender, byte[] response)
        {
            if (IsFinished || !IsWaiting || sender != WaitingDuelist)
                return;

            IsWaiting = false;
            Replay?.RecordResponse(response);
            _duel.SetResponse(response);
            Process();
        }

        public void Surrender(DuelTeam team)
        {
            if (IsFinished) return;
            byte winnerCore = (byte)(team == _teams[0] ? 1 : 0);
            BroadcastWin(winnerCore, DuelMessage.WinReasonSurrendered);
            Finish(_teams[winnerCore]);
        }

        private void Process()
        {
            while (!IsFinished)
            {
                var status = _duel.Process();
                foreach (var msg in CoreMessage.Split(_duel.GetMessage()))
                {
                    ProcessMessage(msg);
                    if (IsFinished)
                        return;
                }

                if (status == OCG_DuelStatus.OCG_DUEL_STATUS_AWAITING)
                {
                    IsWaiting = true;
                    return;
                }

                if (status != OCG_DuelStatus.OCG_DUEL_STATUS_CONTINUE)
                {
                    Finish(null);
                    return;
                }
            }
        }

        private void ProcessMessage(byte[] msg)
        {
            if (!PreAnalyze(msg)) return;
            RunQueries(CardQuery.GetPreQueries(msg));
            Distribute(msg);
            RunQueries(CardQuery.GetPostQueries(msg));
            PostAnalyze(msg);
        }

        private bool PreAnalyze(byte[] msg)
        {
            var type = CoreMessage.GetMessageType(msg);

            if (type == GameMessage.Retry)
            {
                if (_retryCount[_waitingTeam]++ < 1)
                {
                    Replay?.PopLastResponse();
                    if (_lastHint != null)
                        WaitingDuelist?.Client?.OnMessage(_lastHint);
                    if (_lastRequest != null)
                        WaitingDuelist?.Client?.OnMessage(_lastRequest);
                    return false;
                }
            }
            else if (type == GameMessage.Hint && (HintType)msg[1] == HintType.SelectMsg)
            {
                _lastHint = msg;
            }
            else if (type == GameMessage.TagSwap)
            {
                _teams[msg[1]].AdvanceActiveDuelist();
            }
            else if (type == GameMessage.MatchKill)
            {
                MatchKillReason = BinaryPrimitives.ReadUInt32LittleEndian(msg.AsSpan(1, 4));
            }
            else if (type == GameMessage.NewTurn)
            {
                TurnCount++;
            }
            else if (CoreMessage.RequiresAnswer(type))
            {
                _waitingTeam = CoreMessage.GetReceivingTeam(msg);
                WaitingDuelist = _teams[_waitingTeam].ActiveDuelist;
                _lastRequest = msg;
            }

            return true;
        }

        private void RunQueries(List<QueryRequest> requests)
        {
            foreach (var req in requests)
            {
                if (req.IsSingle)
                {
                    var qInfo = new OCG_QueryInfo
                    {
                        flags = req.Flags,
                        con = req.Con,
                        loc = (uint)req.Loc,
                        seq = req.Seq,
                        overlay_seq = 0
                    };
                    byte[] full = _duel.Query(in qInfo);
                    Replay?.RecordMessage(DuelMessage.UpdateCard(req.Con, req.Loc, (byte)req.Seq, full));
                    byte[] ownerBuf = CardQuery.StripSingleQuery(full, forOpponent: false);
                    byte[] oppBuf = CardQuery.StripSingleQuery(full, forOpponent: true);
                    _teams[req.Con].SendToTeam(DuelMessage.UpdateCard(req.Con, req.Loc, (byte)req.Seq, ownerBuf));
                    _teams[1 - req.Con].SendToTeam(DuelMessage.UpdateCard(req.Con, req.Loc, (byte)req.Seq, oppBuf));
                }
                else
                {
                    if (req.Loc == CardLocation.Deck && Replay == null)
                        continue;

                    var qInfo = new OCG_QueryInfo { flags = req.Flags, con = req.Con, loc = (uint)req.Loc };
                    byte[] full = _duel.QueryLocation(in qInfo);
                    Replay?.RecordMessage(DuelMessage.UpdateData(req.Con, req.Loc, full));

                    if (req.Loc == CardLocation.Deck)
                        continue; // Multirole only queries Deck to record into replays


                    if (req.Loc == CardLocation.Extra)
                    {
                        _teams[req.Con].SendToTeam(DuelMessage.UpdateData(req.Con, req.Loc, full));
                        continue;
                    }

                    byte[] ownerBuf = CardQuery.StripLocationQuery(full, forOpponent: false);
                    byte[] oppBuf = CardQuery.StripLocationQuery(full, forOpponent: true);
                    _teams[req.Con].SendToTeam(DuelMessage.UpdateData(req.Con, req.Loc, ownerBuf));
                    _teams[1 - req.Con].SendToTeam(DuelMessage.UpdateData(req.Con, req.Loc, oppBuf));
                }
            }
        }

        private void Distribute(byte[] msg)
        {
            Replay?.RecordMessage(msg);
            switch (CoreMessage.GetDistributionType(msg))
            {
                case MsgDistType.SpecificTeamDuelistStripped:
                    {
                        byte team = CoreMessage.GetReceivingTeam(msg);
                        _teams[team].ActiveDuelist.Client?.OnMessage(MessageStripper.StripForTeam(team, msg));
                        break;
                    }
                case MsgDistType.SpecificTeamDuelist:
                    _teams[CoreMessage.GetReceivingTeam(msg)].ActiveDuelist.Client?.OnMessage(msg);
                    break;
                case MsgDistType.SpecificTeam:
                    _teams[CoreMessage.GetReceivingTeam(msg)].SendToTeam(msg);
                    break;
                case MsgDistType.EveryoneExceptTeamDuelist:
                    SendToAllExcept(_teams[CoreMessage.GetReceivingTeam(msg)].ActiveDuelist, msg);
                    break;
                case MsgDistType.EveryoneStripped:
                    _teams[0].SendToTeam(MessageStripper.StripForTeam(0, msg));
                    _teams[1].SendToTeam(MessageStripper.StripForTeam(1, msg));
                    break;
                case MsgDistType.Everyone:
                    _teams[0].SendToTeam(msg);
                    _teams[1].SendToTeam(msg);
                    break;
            }
        }

        private void PostAnalyze(byte[] msg)
        {
            var type = CoreMessage.GetMessageType(msg);
            if (type == GameMessage.Retry)
            {
                byte winnerCore = (byte)(1 - _waitingTeam);
                BroadcastWin(winnerCore, DuelMessage.WinReasonWrongResponse);
                Finish(_teams[winnerCore]);
            }
            else if (type == GameMessage.Win)
            {
                Finish(msg[1] > 1 ? null : _teams[msg[1]]);
            }
            else if (CoreMessage.RequiresAnswer(type))
            {
                SendToAllExcept(WaitingDuelist, DuelMessage.Waiting());
            }
        }

        private void SendToAllExcept(Duelist excluded, byte[] msg)
        {
            foreach (var team in _teams)
                foreach (var duelist in team.Duelists)
                    if (duelist != excluded)
                        duelist.Client?.OnMessage(msg);
        }

        private void BroadcastWin(byte winnerCore, byte reason)
        {
            var winMsg = DuelMessage.Win(winnerCore, reason);
            Replay?.RecordMessage(winMsg);
            _teams[0].SendToTeam(winMsg);
            _teams[1].SendToTeam(winMsg);
        }

        private void Finish(DuelTeam winner)
        {
            Winner = winner;
            IsWaiting = false;
            WaitingDuelist = null;
            IsFinished = true;
            OnFinished?.Invoke(this);
        }
    }
}