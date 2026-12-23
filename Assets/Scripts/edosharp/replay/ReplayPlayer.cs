using System;
using Edosharp.Client;
using Edosharp.Core;
using Edosharp.Core.Enums;
using Edosharp.Core.Structs;
using Edosharp.Messages;

namespace Edosharp.Replay
{
    public readonly struct ReplaySimulationResult
    {
        public readonly bool Ok;
        public readonly uint Turns;
        public readonly byte Winner; // 0, 1, 2 = draw, 255 = unfinished/surrender
        public readonly int ResponsesConsumed;
        public readonly int TotalResponses;

        public ReplaySimulationResult(bool ok, uint turns, byte winner, int consumed, int total)
        {
            Ok = ok;
            Turns = turns;
            Winner = winner;
            ResponsesConsumed = consumed;
            TotalResponses = total;
        }
    }

    public sealed class ReplayPlayer
    {
        public DuelReplay Replay { get; }
        public LocalDuelClient Client { get; private set; }
        public DuelState State => Client.State;
        public int Cursor { get; private set; }
        public int TotalMessages => Replay.Messages.Count;
        public bool IsFinished => Cursor >= TotalMessages;
        public uint CurrentTurn => State.Turn;

        public event Action<DuelEvent> OnEvent;

        public ReplayPlayer(DuelReplay replay)
        {
            Replay = replay ?? throw new ArgumentNullException(nameof(replay));
            Rewind();
        }

        public void Rewind()
        {
            Cursor = 0;
            Client = new LocalDuelClient();
            Client.OnEvent += ev => OnEvent?.Invoke(ev);
        }

        public bool StepOne()
        {
            if (IsFinished) return false;
            Client.OnMessage(Replay.Messages[Cursor++]);
            Client.StepOne();
            return true;
        }

        public int Step(int count)
        {
            int stepped = 0;
            while (stepped < count && StepOne())
                stepped++;
            return stepped;
        }

        public bool StepToNextTurn()
        {
            uint startTurn = CurrentTurn;
            bool moved = false;
            while (StepOne())
            {
                moved = true;
                if (CurrentTurn > startTurn)
                    return true;
            }
            return moved;
        }

        public void JumpToTurn(uint targetTurn)
        {
            if (targetTurn <= CurrentTurn)
                Rewind();

            while (!IsFinished && CurrentTurn < targetTurn)
                StepOne();
        }

        public void DrainAll()
        {
            while (StepOne()) { }
        }

        /// <summary>
        /// Deterministically re-simulates the embedded YRP1 replay through a fresh OCG_Duel.
        /// </summary>
        public static ReplaySimulationResult SimulateYrp1(DuelReplay replay)
        {
            if (replay == null || !replay.HasYrp1Data)
                throw new InvalidOperationException("Replay does not contain embedded YRP1 deck/seed data.");

            var player = new OCG_Player
            {
                startingLP = replay.StartingLP,
                startingDrawCount = replay.StartingDraw,
                drawCountPerTurn = replay.DrawPerTurn
            };

            using var duel = new OCG_Duel(player, player, replay.Flags, replay.Seed);

            var info = new OCG_NewCardInfo
            {
                team = 0,
                duelist = 0,
                con = 0,
                loc = 0,
                seq = 0,
                pos = (uint)CardPosition.FaceDownDefence
            };
            foreach (uint code in replay.ExtraCards)
            {
                info.code = code;
                duel.AddCard(in info);
            }

            AddTeam(duel, 0, replay.Team0Duelists);
            AddTeam(duel, 1, replay.Team1Duelists);

            duel.Start();

            uint turns = 0;
            byte winner = 255;
            bool hadRetry = false;
            int respIdx = 0;

            while (true)
            {
                var status = duel.Process();
                foreach (var msg in CoreMessage.Split(duel.GetMessage()))
                {
                    var type = CoreMessage.GetMessageType(msg);
                    if (type == GameMessage.NewTurn) turns++;
                    else if (type == GameMessage.Win && msg.Length >= 2) winner = msg[1];
                    else if (type == GameMessage.Retry) hadRetry = true;
                }

                if (status == OCG_DuelStatus.OCG_DUEL_STATUS_AWAITING)
                {
                    if (respIdx >= replay.Responses.Count)
                        break;
                    duel.SetResponse(replay.Responses[respIdx++]);
                }
                else if (status != OCG_DuelStatus.OCG_DUEL_STATUS_CONTINUE)
                {
                    break;
                }
            }

            return new ReplaySimulationResult(!hadRetry, turns, winner, respIdx, replay.Responses.Count);
        }

        private static void AddTeam(OCG_Duel duel, byte team, System.Collections.Generic.IReadOnlyCollection<ReplayDuelist> duelists)
        {
            byte idx = 0;
            foreach (var d in duelists)
            {
                var info = new OCG_NewCardInfo
                {
                    team = team,
                    duelist = idx,
                    con = team,
                    loc = (uint)CardLocation.Deck,
                    seq = 0,
                    pos = (uint)CardPosition.FaceDownDefence
                };
                foreach (uint code in d.Main)
                {
                    info.code = code;
                    duel.AddCard(in info);
                }

                info.loc = (uint)CardLocation.Extra;
                foreach (uint code in d.Extra)
                {
                    info.code = code;
                    duel.AddCard(in info);
                }
                idx++;
            }
        }
    }
}