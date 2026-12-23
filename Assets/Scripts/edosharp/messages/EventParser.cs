using System.Collections.Generic;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public static class EventParser
    {
        /// <summary>
        /// Decodes any non-prompt core message into a typed DuelEvent (or SimpleEvent for unknown/empty messages).
        /// </summary>
        public static DuelEvent Parse(byte[] msg)
        {
            var r = new MsgReader(msg);
            var type = (GameMessage)r.ReadByte();

            return type switch
            {
                GameMessage.Start => new StartEvent
                {
                    PlayerType = r.ReadByte(),
                    Lp0 = r.ReadUInt32(),
                    Lp1 = r.ReadUInt32(),
                    Deck0 = r.ReadUInt16(),
                    Extra0 = r.ReadUInt16(),
                    Deck1 = r.ReadUInt16(),
                    Extra1 = r.ReadUInt16()
                },
                GameMessage.Win => new WinEvent { Winner = r.ReadByte(), Reason = r.ReadByte() },
                GameMessage.NewTurn => new NewTurnEvent { Player = r.ReadByte() },
                GameMessage.NewPhase => new NewPhaseEvent { Phase = (DuelPhase)r.ReadUInt16() },
                GameMessage.Draw => ParseDraw(ref r),
                GameMessage.Move => new MoveEvent
                {
                    Code = r.ReadUInt32(),
                    Previous = r.ReadLocInfo(),
                    Current = r.ReadLocInfo(),
                    Reason = (CardReason)r.ReadUInt32()
                },
                GameMessage.PosChange => new PosChangeEvent
                {
                    Code = r.ReadUInt32(),
                    Con = r.ReadByte(),
                    Loc = (CardLocation)r.ReadByte(),
                    Seq = r.ReadByte(),
                    PrevPos = (CardPosition)r.ReadByte(),
                    CurrPos = (CardPosition)r.ReadByte()
                },
                GameMessage.Set => new SetEvent { Code = r.ReadUInt32(), Loc = r.ReadLocInfo() },
                GameMessage.Swap => new SwapEvent
                {
                    Code1 = r.ReadUInt32(),
                    Loc1 = r.ReadLocInfo(),
                    Code2 = r.ReadUInt32(),
                    Loc2 = r.ReadLocInfo()
                },
                GameMessage.ShuffleDeck => new ShuffleDeckEvent { Player = r.ReadByte() },
                GameMessage.ShuffleHand or GameMessage.ShuffleExtra => ParseShuffleCards(type, ref r),
                GameMessage.ShuffleSetCard => ParseShuffleSetCard(ref r),
                GameMessage.SwapGraveDeck => new SwapGraveDeckEvent { Player = r.ReadByte() },
                GameMessage.DeckTop => new DeckTopEvent
                {
                    Player = r.ReadByte(),
                    Seq = r.ReadUInt32(),
                    Code = r.ReadUInt32(),
                    Position = (CardPosition)r.ReadUInt32()
                },
                GameMessage.Damage or GameMessage.Recover or GameMessage.LpUpdate or GameMessage.PayLpCost =>
                    new LpEvent(type) { Player = r.ReadByte(), Amount = r.ReadUInt32() },
                GameMessage.Summoning or GameMessage.SpSummoning or GameMessage.FlipSummoning =>
                    new SummoningEvent(type) { Code = r.ReadUInt32(), Loc = r.ReadLocInfo() },
                GameMessage.Chaining => new ChainingEvent
                {
                    Code = r.ReadUInt32(),
                    Loc = r.ReadLocInfo(),
                    TriggerCon = r.ReadByte(),
                    TriggerLoc = (CardLocation)r.ReadByte(),
                    TriggerSeq = r.ReadUInt32(),
                    Description = r.ReadUInt64(),
                    ChainNumber = r.ReadUInt32()
                },
                GameMessage.Chained or GameMessage.ChainSolving or GameMessage.ChainSolved
                or GameMessage.ChainNegated or GameMessage.ChainDisabled =>
                    new ChainStepEvent(type) { ChainNumber = r.ReadByte() },
                GameMessage.Attack => new AttackEvent { Attacker = r.ReadLocInfo(), Defender = r.ReadLocInfo() },
                GameMessage.Battle => new BattleEvent
                {
                    Attacker = r.ReadLocInfo(),
                    AttackerAtk = r.ReadUInt32(),
                    AttackerDef = r.ReadUInt32(),
                    AttackerDestroyed = r.ReadBool(),
                    Defender = r.ReadLocInfo(),
                    DefenderAtk = r.ReadUInt32(),
                    DefenderDef = r.ReadUInt32(),
                    DefenderDestroyed = r.ReadBool()
                },
                GameMessage.Equip or GameMessage.CardTarget or GameMessage.CancelTarget =>
                    new CardPairEvent(type) { Source = r.ReadLocInfo(), Target = r.ReadLocInfo() },
                GameMessage.AddCounter or GameMessage.RemoveCounter => new CounterEvent(type)
                {
                    CounterType = r.ReadUInt16(),
                    Con = r.ReadByte(),
                    Loc = (CardLocation)r.ReadByte(),
                    Seq = r.ReadByte(),
                    Count = r.ReadUInt16()
                },
                GameMessage.ConfirmCards or GameMessage.ConfirmDecktop or GameMessage.ConfirmExtratop =>
                    ParseConfirmCards(type, ref r),
                GameMessage.TossCoin or GameMessage.TossDice => ParseToss(type, ref r),
                GameMessage.Hint => new HintEvent
                {
                    HintType = (HintType)r.ReadByte(),
                    Player = r.ReadByte(),
                    Data = r.ReadUInt64()
                },
                GameMessage.CardHint => new CardHintEvent
                {
                    Loc = r.ReadLocInfo(),
                    HintType = (CardHintType)r.ReadByte(),
                    Value = r.ReadUInt64()
                },
                GameMessage.PlayerHint => new PlayerHintEvent
                {
                    Player = r.ReadByte(),
                    HintType = (PlayerHintType)r.ReadByte(),
                    Value = r.ReadUInt64()
                },
                GameMessage.FieldDisabled => new FieldDisabledEvent { DisabledMask = r.ReadUInt32() },
                GameMessage.RemoveCards => ParseRemoveCards(ref r),
                GameMessage.UpdateCard => ParseUpdateCard(ref r),
                GameMessage.UpdateData => ParseUpdateData(ref r),
                GameMessage.BecomeTarget or GameMessage.CardSelected => ParseCardLocations(type, ref r),
                GameMessage.RandomSelected => ParseRandomSelected(ref r),
                GameMessage.MissedEffect => new MissedEffectEvent { Loc = r.ReadLocInfo(), Code = r.ReadUInt32() },
                GameMessage.HandResult => ParseHandResult(ref r),
                GameMessage.MatchKill => new MatchKillEvent { CardCode = r.ReadUInt32() },
                GameMessage.TagSwap => ParseTagSwap(ref r),
                _ => new SimpleEvent(type)
            };
        }

        private static DrawEvent ParseDraw(ref MsgReader r)
        {
            var e = new DrawEvent { Player = r.ReadByte() };
            uint count = r.ReadUInt32();
            e.Cards = new List<DrawnCard>((int)count);
            for (uint i = 0; i < count; i++)
                e.Cards.Add(new DrawnCard(r.ReadUInt32(), (CardPosition)r.ReadUInt32()));
            return e;
        }

        private static ShuffleCardsEvent ParseShuffleCards(GameMessage type, ref MsgReader r)
        {
            var e = new ShuffleCardsEvent(type) { Player = r.ReadByte() };
            uint count = r.ReadUInt32();
            e.Codes = new List<uint>((int)count);
            for (uint i = 0; i < count; i++)
                e.Codes.Add(r.ReadUInt32());
            return e;
        }

        private static ShuffleSetCardEvent ParseShuffleSetCard(ref MsgReader r)
        {
            var e = new ShuffleSetCardEvent { Location = (CardLocation)r.ReadByte() };
            byte count = r.ReadByte();
            e.From = new List<LocInfo>(count);
            e.To = new List<LocInfo>(count);
            for (int i = 0; i < count; i++) e.From.Add(r.ReadLocInfo());
            for (int i = 0; i < count; i++) e.To.Add(r.ReadLocInfo());
            return e;
        }

        private static ConfirmCardsEvent ParseConfirmCards(GameMessage type, ref MsgReader r)
        {
            var e = new ConfirmCardsEvent(type) { Player = r.ReadByte() };
            uint count = r.ReadUInt32();
            e.Cards = new List<CardRef>((int)count);
            for (uint i = 0; i < count; i++)
            {
                uint code = r.ReadUInt32();
                byte con = r.ReadByte();
                var loc = (CardLocation)r.ReadByte();
                uint seq = r.ReadUInt32();
                e.Cards.Add(new CardRef(code, con, loc, seq));
            }
            return e;
        }

        private static TossEvent ParseToss(GameMessage type, ref MsgReader r)
        {
            var e = new TossEvent(type) { Player = r.ReadByte() };
            byte count = r.ReadByte();
            e.Results = new List<byte>(count);
            for (int i = 0; i < count; i++)
                e.Results.Add(r.ReadByte());
            return e;
        }

        private static RemoveCardsEvent ParseRemoveCards(ref MsgReader r)
        {
            uint count = r.ReadUInt32();
            var e = new RemoveCardsEvent { Cards = new List<LocInfo>((int)count) };
            for (uint i = 0; i < count; i++)
                e.Cards.Add(r.ReadLocInfo());
            return e;
        }

        private static UpdateCardEvent ParseUpdateCard(ref MsgReader r) => new UpdateCardEvent
        {
            Con = r.ReadByte(),
            Loc = (CardLocation)r.ReadByte(),
            Seq = r.ReadByte(),
            Card = ReadOneCardQuery(ref r)
        };

        private static UpdateDataEvent ParseUpdateData(ref MsgReader r)
        {
            var e = new UpdateDataEvent
            {
                Con = r.ReadByte(),
                Loc = (CardLocation)r.ReadByte(),
                Cards = new List<CardQueryData>()
            };

            if (r.Remaining < 4) return e;
            uint payloadLen = r.ReadUInt32();
            int end = r.Position + (int)payloadLen;

            while (r.Position < end && r.Remaining >= 2)
                e.Cards.Add(ReadOneCardQuery(ref r));

            return e;
        }

        public static CardQueryData ReadOneCardQuery(ref MsgReader r)
        {
            if (r.Remaining < 2) return null;
            ushort firstSize = r.ReadUInt16();
            if (firstSize == 0) return null;

            var q = new CardQueryData();
            ushort size = firstSize;

            while (true)
            {
                int chunkEnd = r.Position + size;
                var flag = (QueryFlags)r.ReadUInt32();
                q.Flags |= flag;

                switch (flag)
                {
                    case QueryFlags.Code: q.Code = r.ReadUInt32(); break;
                    case QueryFlags.Position: q.Position = (CardPosition)r.ReadUInt32(); break;
                    case QueryFlags.Alias: q.Alias = r.ReadUInt32(); break;
                    case QueryFlags.Type: q.Type = (CardType)r.ReadUInt32(); break;
                    case QueryFlags.Level: q.Level = r.ReadUInt32(); break;
                    case QueryFlags.Rank: q.Rank = r.ReadUInt32(); break;
                    case QueryFlags.Attribute: q.Attribute = r.ReadUInt32(); break;
                    case QueryFlags.Race: q.Race = r.ReadUInt64(); break;
                    case QueryFlags.Attack: q.Attack = r.ReadInt32(); break;
                    case QueryFlags.Defense: q.Defense = r.ReadInt32(); break;
                    case QueryFlags.BaseAttack: q.BaseAttack = r.ReadInt32(); break;
                    case QueryFlags.BaseDefense: q.BaseDefense = r.ReadInt32(); break;
                    case QueryFlags.Reason: q.Reason = (CardReason)r.ReadUInt32(); break;
                    case QueryFlags.Cover: q.Cover = r.ReadUInt32(); break;
                    case QueryFlags.ReasonCard: q.ReasonCard = r.ReadLocInfo(); break;
                    case QueryFlags.EquipCard: q.EquipCard = r.ReadLocInfo(); break;
                    case QueryFlags.TargetCard:
                        {
                            uint n = r.ReadUInt32();
                            q.Targets = new List<LocInfo>((int)n);
                            for (uint i = 0; i < n; i++) q.Targets.Add(r.ReadLocInfo());
                            break;
                        }
                    case QueryFlags.OverlayCard:
                        {
                            uint n = r.ReadUInt32();
                            q.Overlays = new List<uint>((int)n);
                            for (uint i = 0; i < n; i++) q.Overlays.Add(r.ReadUInt32());
                            break;
                        }
                    case QueryFlags.Counters:
                        {
                            uint n = r.ReadUInt32();
                            q.Counters = new List<uint>((int)n);
                            for (uint i = 0; i < n; i++) q.Counters.Add(r.ReadUInt32());
                            break;
                        }
                    case QueryFlags.Owner: q.Owner = r.ReadByte(); break;
                    case QueryFlags.Status: q.Status = r.ReadUInt32(); break;
                    case QueryFlags.IsPublic: q.IsPublic = r.ReadBool(); break;
                    case QueryFlags.LScale: q.LScale = r.ReadUInt32(); break;
                    case QueryFlags.RScale: q.RScale = r.ReadUInt32(); break;
                    case QueryFlags.Link:
                        q.Link = r.ReadUInt32();
                        q.LinkMarker = r.ReadUInt32();
                        break;
                    case QueryFlags.IsHidden: q.IsHidden = r.ReadBool(); break;
                    case QueryFlags.End:
                        return q;
                    default:
                        r.Skip(chunkEnd - r.Position);
                        break;
                }

                if (r.Remaining < 2) return q;
                size = r.ReadUInt16();
                if (size == 0) return q;
            }
        }

        private static CardLocationsEvent ParseCardLocations(GameMessage type, ref MsgReader r)
        {
            uint count = r.ReadUInt32();
            var e = new CardLocationsEvent(type) { Cards = new List<LocInfo>((int)count) };
            for (uint i = 0; i < count; i++)
                e.Cards.Add(r.ReadLocInfo());
            return e;
        }

        private static RandomSelectedEvent ParseRandomSelected(ref MsgReader r)
        {
            var e = new RandomSelectedEvent { Player = r.ReadByte() };
            uint count = r.ReadUInt32();
            e.Cards = new List<LocInfo>((int)count);
            for (uint i = 0; i < count; i++)
                e.Cards.Add(r.ReadLocInfo());
            return e;
        }

        private static HandResultEvent ParseHandResult(ref MsgReader r)
        {
            byte res = r.ReadByte();
            return new HandResultEvent
            {
                Player0Choice = (byte)(res & 0x3),
                Player1Choice = (byte)((res >> 2) & 0x3)
            };
        }

        private static TagSwapEvent ParseTagSwap(ref MsgReader r)
        {
            var e = new TagSwapEvent
            {
                Player = r.ReadByte(),
                MainDeckCount = r.ReadUInt32(),
                ExtraDeckCount = r.ReadUInt32(),
                ExtraPendulumCount = r.ReadUInt32()
            };
            uint handCount = r.ReadUInt32();
            e.TopDeckCode = r.ReadUInt32();

            e.Hand = new List<DrawnCard>((int)handCount);
            for (uint i = 0; i < handCount; i++)
                e.Hand.Add(new DrawnCard(r.ReadUInt32(), (CardPosition)r.ReadUInt32()));

            e.Extra = new List<DrawnCard>((int)e.ExtraDeckCount);
            for (uint i = 0; i < e.ExtraDeckCount; i++)
                e.Extra.Add(new DrawnCard(r.ReadUInt32(), (CardPosition)r.ReadUInt32()));

            return e;
        }
    }
}