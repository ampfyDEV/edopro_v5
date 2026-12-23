using System.Collections.Generic;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public static class PromptParser
    {
        /// <summary>
        /// Decodes any RequiresAnswer message into a typed DuelPrompt, or returns null if not a prompt.
        /// </summary>
        public static DuelPrompt Parse(byte[] msg)
        {
            var r = new MsgReader(msg);
            var type = (GameMessage)r.ReadByte();

            return type switch
            {
                GameMessage.SelectIdleCmd => ParseIdleCmd(ref r),
                GameMessage.SelectBattleCmd => ParseBattleCmd(ref r),
                GameMessage.SelectEffectYn => ParseEffectYesNo(ref r),
                GameMessage.SelectYesNo => ParseYesNo(ref r),
                GameMessage.SelectOption => ParseOption(ref r),
                GameMessage.SelectCard => ParseSelectCard(ref r),
                GameMessage.SelectUnselect => ParseSelectUnselect(ref r),
                GameMessage.SelectChain => ParseSelectChain(ref r),
                GameMessage.SelectPlace or GameMessage.SelectDisfield => ParseSelectPlace(type, ref r),
                GameMessage.SelectPosition => ParseSelectPosition(ref r),
                GameMessage.SelectTribute => ParseSelectTribute(ref r),
                GameMessage.SelectCounter => ParseSelectCounter(ref r),
                GameMessage.SelectSum => ParseSelectSum(ref r),
                GameMessage.SortCard or GameMessage.SortChain => ParseSortCard(type, ref r),
                GameMessage.AnnounceRace => ParseAnnounceRace(ref r),
                GameMessage.AnnounceAttrib => ParseAnnounceAttribute(ref r),
                GameMessage.AnnounceCard => ParseAnnounceCard(ref r),
                GameMessage.AnnounceNumber => ParseAnnounceNumber(ref r),
                GameMessage.RockPaperScissors => new RockPaperScissorsPrompt(r.ReadByte()),
                _ => null
            };
        }

        private static IdleCmdPrompt ParseIdleCmd(ref MsgReader r)
        {
            var p = new IdleCmdPrompt(r.ReadByte());
            p.Summonable = ReadCardRefs(ref r, seqIsByte: false);
            p.SpSummonable = ReadCardRefs(ref r, seqIsByte: false);
            p.Repositionable = ReadCardRefs(ref r, seqIsByte: true); // playerop.cpp:96 writes uint8 seq
            p.MonsterSettable = ReadCardRefs(ref r, seqIsByte: false);
            p.SpellSettable = ReadCardRefs(ref r, seqIsByte: false);
            p.Activatable = ReadIdleOrBattleActivatables(ref r);
            p.CanBattlePhase = r.ReadBool();
            p.CanEndPhase = r.ReadBool();
            p.CanShuffleHand = r.ReadBool();
            return p;
        }

        private static BattleCmdPrompt ParseBattleCmd(ref MsgReader r)
        {
            var p = new BattleCmdPrompt(r.ReadByte());
            p.Activatable = ReadIdleOrBattleActivatables(ref r);

            uint atkCount = r.ReadUInt32();
            p.Attackable = new List<AttackableCard>((int)atkCount);
            for (uint i = 0; i < atkCount; i++)
            {
                uint code = r.ReadUInt32();
                byte con = r.ReadByte();
                var loc = (CardLocation)r.ReadByte();
                uint seq = r.ReadByte(); // playerop.cpp:42 writes uint8 seq
                bool direct = r.ReadBool();
                p.Attackable.Add(new AttackableCard(new CardRef(code, con, loc, seq), direct));
            }

            p.CanMainPhase2 = r.ReadBool();
            p.CanEndPhase = r.ReadBool();
            return p;
        }

        private static EffectYesNoPrompt ParseEffectYesNo(ref MsgReader r) => new EffectYesNoPrompt(r.ReadByte())
        {
            Code = r.ReadUInt32(),
            Loc = r.ReadLocInfo(),
            Description = r.ReadUInt64()
        };

        private static YesNoPrompt ParseYesNo(ref MsgReader r) => new YesNoPrompt(r.ReadByte())
        {
            Description = r.ReadUInt64()
        };

        private static OptionPrompt ParseOption(ref MsgReader r)
        {
            var p = new OptionPrompt(r.ReadByte());
            byte count = r.ReadByte();
            p.Options = new List<ulong>(count);
            for (int i = 0; i < count; i++)
                p.Options.Add(r.ReadUInt64());
            return p;
        }

        private static SelectCardPrompt ParseSelectCard(ref MsgReader r)
        {
            var p = new SelectCardPrompt(r.ReadByte())
            {
                Cancelable = r.ReadBool(),
                Min = r.ReadUInt32(),
                Max = r.ReadUInt32()
            };
            p.Cards = ReadSelectableCards(ref r);
            return p;
        }

        private static SelectUnselectPrompt ParseSelectUnselect(ref MsgReader r)
        {
            var p = new SelectUnselectPrompt(r.ReadByte())
            {
                Finishable = r.ReadBool(),
                Cancelable = r.ReadBool(),
                Min = r.ReadUInt32(),
                Max = r.ReadUInt32()
            };
            p.Selectable = ReadSelectableCards(ref r);
            p.Unselectable = ReadSelectableCards(ref r);
            return p;
        }

        private static SelectChainPrompt ParseSelectChain(ref MsgReader r)
        {
            var p = new SelectChainPrompt(r.ReadByte())
            {
                SpeCount = r.ReadByte(),
                Forced = r.ReadBool(),
                HintTimingSelf = r.ReadUInt32(),
                HintTimingOpp = r.ReadUInt32()
            };

            uint count = r.ReadUInt32();
            p.Chains = new List<ActivatableCard>((int)count);
            for (uint i = 0; i < count; i++)
            {
                uint code = r.ReadUInt32();
                var loc = r.ReadLocInfo();
                ulong desc = r.ReadUInt64();
                var mode = (EffectClientMode)r.ReadByte();
                p.Chains.Add(new ActivatableCard(code, loc, desc, mode));
            }
            return p;
        }

        private static SelectPlacePrompt ParseSelectPlace(GameMessage type, ref MsgReader r) =>
            new SelectPlacePrompt(type, r.ReadByte())
            {
                Count = r.ReadByte(),
                UnavailableMask = r.ReadUInt32()
            };

        private static SelectPositionPrompt ParseSelectPosition(ref MsgReader r) =>
            new SelectPositionPrompt(r.ReadByte())
            {
                Code = r.ReadUInt32(),
                AvailablePositions = (CardPosition)r.ReadByte()
            };

        private static SelectTributePrompt ParseSelectTribute(ref MsgReader r)
        {
            var p = new SelectTributePrompt(r.ReadByte())
            {
                Cancelable = r.ReadBool(),
                Min = r.ReadUInt32(),
                Max = r.ReadUInt32()
            };
            uint count = r.ReadUInt32();
            p.Cards = new List<TributeCard>((int)count);
            for (uint i = 0; i < count; i++)
            {
                uint code = r.ReadUInt32();
                byte con = r.ReadByte();
                var loc = (CardLocation)r.ReadByte();
                uint seq = r.ReadUInt32();
                byte relParam = r.ReadByte();
                p.Cards.Add(new TributeCard(new CardRef(code, con, loc, seq), relParam));
            }
            return p;
        }

        private static SelectCounterPrompt ParseSelectCounter(ref MsgReader r)
        {
            var p = new SelectCounterPrompt(r.ReadByte())
            {
                CounterType = r.ReadUInt16(),
                Count = r.ReadUInt16()
            };
            uint count = r.ReadUInt32();
            p.Cards = new List<CounterCard>((int)count);
            for (uint i = 0; i < count; i++)
            {
                uint code = r.ReadUInt32();
                byte con = r.ReadByte();
                var loc = (CardLocation)r.ReadByte();
                uint seq = r.ReadByte(); // playerop.cpp:751 writes uint8 seq
                ushort avail = r.ReadUInt16();
                p.Cards.Add(new CounterCard(new CardRef(code, con, loc, seq), avail));
            }
            return p;
        }

        private static SelectSumPrompt ParseSelectSum(ref MsgReader r)
        {
            var p = new SelectSumPrompt(r.ReadByte())
            {
                AllowOverflow = r.ReadBool(),
                TargetSum = r.ReadUInt32(),
                Min = r.ReadUInt32(),
                Max = r.ReadUInt32()
            };
            p.MustSelect = ReadSumCards(ref r);
            p.Selectable = ReadSumCards(ref r);
            return p;
        }

        private static SortCardPrompt ParseSortCard(GameMessage type, ref MsgReader r)
        {
            var p = new SortCardPrompt(type, r.ReadByte());
            uint count = r.ReadUInt32();
            p.Cards = new List<CardRef>((int)count);
            for (uint i = 0; i < count; i++)
            {
                uint code = r.ReadUInt32();
                byte con = r.ReadByte();
                var loc = (CardLocation)r.ReadUInt32(); // playerop.cpp:893 writes uint32 loc
                uint seq = r.ReadUInt32();
                p.Cards.Add(new CardRef(code, con, loc, seq));
            }
            return p;
        }

        private static AnnounceRacePrompt ParseAnnounceRace(ref MsgReader r) =>
            new AnnounceRacePrompt(r.ReadByte())
            {
                Count = r.ReadByte(),
                AvailableRaces = r.ReadUInt64()
            };

        private static AnnounceAttributePrompt ParseAnnounceAttribute(ref MsgReader r) =>
            new AnnounceAttributePrompt(r.ReadByte())
            {
                Count = r.ReadByte(),
                AvailableAttributes = r.ReadUInt32()
            };

        private static AnnounceCardPrompt ParseAnnounceCard(ref MsgReader r)
        {
            var p = new AnnounceCardPrompt(r.ReadByte());
            byte count = r.ReadByte();
            p.Opcodes = new List<ulong>(count);
            for (int i = 0; i < count; i++)
                p.Opcodes.Add(r.ReadUInt64());
            return p;
        }

        private static AnnounceNumberPrompt ParseAnnounceNumber(ref MsgReader r)
        {
            var p = new AnnounceNumberPrompt(r.ReadByte());
            byte count = r.ReadByte();
            p.Options = new List<ulong>(count);
            for (int i = 0; i < count; i++)
                p.Options.Add(r.ReadUInt64());
            return p;
        }

        private static List<CardRef> ReadCardRefs(ref MsgReader r, bool seqIsByte)
        {
            uint count = r.ReadUInt32();
            var list = new List<CardRef>((int)count);
            for (uint i = 0; i < count; i++)
            {
                uint code = r.ReadUInt32();
                byte con = r.ReadByte();
                var loc = (CardLocation)r.ReadByte();
                uint seq = seqIsByte ? r.ReadByte() : r.ReadUInt32();
                list.Add(new CardRef(code, con, loc, seq));
            }
            return list;
        }

        private static List<ActivatableCard> ReadIdleOrBattleActivatables(ref MsgReader r)
        {
            uint count = r.ReadUInt32();
            var list = new List<ActivatableCard>((int)count);
            for (uint i = 0; i < count; i++)
            {
                uint code = r.ReadUInt32();
                byte con = r.ReadByte();
                var loc = (CardLocation)r.ReadByte();
                uint seq = r.ReadUInt32();
                ulong desc = r.ReadUInt64();
                var mode = (EffectClientMode)r.ReadByte();
                list.Add(new ActivatableCard(code, new LocInfo(con, loc, seq, 0), desc, mode));
            }
            return list;
        }

        private static List<SelectableCard> ReadSelectableCards(ref MsgReader r)
        {
            uint count = r.ReadUInt32();
            var list = new List<SelectableCard>((int)count);
            for (uint i = 0; i < count; i++)
                list.Add(new SelectableCard(r.ReadUInt32(), r.ReadLocInfo()));
            return list;
        }

        private static List<SumCard> ReadSumCards(ref MsgReader r)
        {
            uint count = r.ReadUInt32();
            var list = new List<SumCard>((int)count);
            for (uint i = 0; i < count; i++)
                list.Add(new SumCard(r.ReadUInt32(), r.ReadLocInfo(), r.ReadUInt32()));
            return list;
        }
    }
}