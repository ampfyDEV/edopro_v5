using System.Collections.Generic;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public abstract class DuelPrompt
    {
        public GameMessage Type { get; }
        public byte Player { get; }

        protected DuelPrompt(GameMessage type, byte player)
        {
            Type = type;
            Player = player;
        }
    }

    public readonly struct CardRef
    {
        public readonly uint Code;
        public readonly byte Con;
        public readonly CardLocation Loc;
        public readonly uint Seq;

        public CardRef(uint code, byte con, CardLocation loc, uint seq)
        {
            Code = code; Con = con; Loc = loc; Seq = seq;
        }
    }

    public readonly struct ActivatableCard
    {
        public readonly uint Code;
        public readonly LocInfo Loc;
        public readonly ulong Description;
        public readonly EffectClientMode ClientMode;

        public ActivatableCard(uint code, LocInfo loc, ulong description, EffectClientMode clientMode)
        {
            Code = code; Loc = loc; Description = description; ClientMode = clientMode;
        }
    }

    public readonly struct AttackableCard
    {
        public readonly CardRef Card;
        public readonly bool DirectAttackable;

        public AttackableCard(CardRef card, bool directAttackable)
        {
            Card = card; DirectAttackable = directAttackable;
        }
    }

    public readonly struct SelectableCard
    {
        public readonly uint Code;
        public readonly LocInfo Loc;

        public SelectableCard(uint code, LocInfo loc)
        {
            Code = code; Loc = loc;
        }
    }

    public readonly struct TributeCard
    {
        public readonly CardRef Card;
        public readonly byte ReleaseParam;

        public TributeCard(CardRef card, byte releaseParam)
        {
            Card = card; ReleaseParam = releaseParam;
        }
    }

    public readonly struct CounterCard
    {
        public readonly CardRef Card;
        public readonly ushort AvailableCount;

        public CounterCard(CardRef card, ushort availableCount)
        {
            Card = card; AvailableCount = availableCount;
        }
    }

    public readonly struct SumCard
    {
        public readonly uint Code;
        public readonly LocInfo Loc;
        public readonly uint SumParam; // low 16 bits = option 1, high 16 bits = optional value 2

        public SumCard(uint code, LocInfo loc, uint sumParam)
        {
            Code = code; Loc = loc; SumParam = sumParam;
        }
    }

    public sealed class IdleCmdPrompt : DuelPrompt
    {
        public List<CardRef> Summonable;
        public List<CardRef> SpSummonable;
        public List<CardRef> Repositionable;
        public List<CardRef> MonsterSettable;
        public List<CardRef> SpellSettable;
        public List<ActivatableCard> Activatable;
        public bool CanBattlePhase;
        public bool CanEndPhase;
        public bool CanShuffleHand;

        public IdleCmdPrompt(byte player) : base(GameMessage.SelectIdleCmd, player) { }
    }

    public sealed class BattleCmdPrompt : DuelPrompt
    {
        public List<ActivatableCard> Activatable;
        public List<AttackableCard> Attackable;
        public bool CanMainPhase2;
        public bool CanEndPhase;

        public BattleCmdPrompt(byte player) : base(GameMessage.SelectBattleCmd, player) { }
    }

    public sealed class EffectYesNoPrompt : DuelPrompt
    {
        public uint Code;
        public LocInfo Loc;
        public ulong Description;

        public EffectYesNoPrompt(byte player) : base(GameMessage.SelectEffectYn, player) { }
    }

    public sealed class YesNoPrompt : DuelPrompt
    {
        public ulong Description;

        public YesNoPrompt(byte player) : base(GameMessage.SelectYesNo, player) { }
    }

    public sealed class OptionPrompt : DuelPrompt
    {
        public List<ulong> Options;

        public OptionPrompt(byte player) : base(GameMessage.SelectOption, player) { }
    }

    public sealed class SelectCardPrompt : DuelPrompt
    {
        public bool Cancelable;
        public uint Min;
        public uint Max;
        public List<SelectableCard> Cards;

        public SelectCardPrompt(byte player) : base(GameMessage.SelectCard, player) { }
    }

    public sealed class SelectUnselectPrompt : DuelPrompt
    {
        public bool Finishable;
        public bool Cancelable;
        public uint Min;
        public uint Max;
        public List<SelectableCard> Selectable;
        public List<SelectableCard> Unselectable;

        public SelectUnselectPrompt(byte player) : base(GameMessage.SelectUnselect, player) { }
    }

    public sealed class SelectChainPrompt : DuelPrompt
    {
        public byte SpeCount;
        public bool Forced;
        public uint HintTimingSelf;
        public uint HintTimingOpp;
        public List<ActivatableCard> Chains;

        public SelectChainPrompt(byte player) : base(GameMessage.SelectChain, player) { }
    }

    public sealed class SelectPlacePrompt : DuelPrompt
    {
        public bool IsDisableField;
        public byte Count;
        public uint UnavailableMask; // bit == 0 means selectable (playerop.cpp:586-592)

        public SelectPlacePrompt(GameMessage type, byte player) : base(type, player)
        {
            IsDisableField = type == GameMessage.SelectDisfield;
        }

        public bool IsAvailable(byte targetPlayer, CardLocation loc, byte seq)
        {
            if (loc != CardLocation.MonsterZone && loc != CardLocation.SpellZone) return false;
            bool isMZone = loc == CardLocation.MonsterZone;
            if (seq > (isMZone ? 6 : 7)) return false;

            uint bit = 1u << seq;
            if (!isMZone) bit <<= 8;
            if (targetPlayer != Player) bit <<= 16;
            return (UnavailableMask & bit) == 0;
        }
    }

    public sealed class SelectPositionPrompt : DuelPrompt
    {
        public uint Code;
        public CardPosition AvailablePositions;

        public SelectPositionPrompt(byte player) : base(GameMessage.SelectPosition, player) { }
    }

    public sealed class SelectTributePrompt : DuelPrompt
    {
        public bool Cancelable;
        public uint Min;
        public uint Max;
        public List<TributeCard> Cards;

        public SelectTributePrompt(byte player) : base(GameMessage.SelectTribute, player) { }
    }

    public sealed class SelectCounterPrompt : DuelPrompt
    {
        public ushort CounterType;
        public ushort Count;
        public List<CounterCard> Cards;

        public SelectCounterPrompt(byte player) : base(GameMessage.SelectCounter, player) { }
    }

    public sealed class SelectSumPrompt : DuelPrompt
    {
        public bool AllowOverflow; // true when core sent 1 (max == 0)
        public uint TargetSum;
        public uint Min;
        public uint Max;
        public List<SumCard> MustSelect;
        public List<SumCard> Selectable;

        public SelectSumPrompt(byte player) : base(GameMessage.SelectSum, player) { }
    }

    public sealed class SortCardPrompt : DuelPrompt
    {
        public bool IsChain;
        public List<CardRef> Cards;

        public SortCardPrompt(GameMessage type, byte player) : base(type, player)
        {
            IsChain = type == GameMessage.SortChain;
        }
    }

    public sealed class AnnounceRacePrompt : DuelPrompt
    {
        public byte Count;
        public ulong AvailableRaces;

        public AnnounceRacePrompt(byte player) : base(GameMessage.AnnounceRace, player) { }
    }

    public sealed class AnnounceAttributePrompt : DuelPrompt
    {
        public byte Count;
        public uint AvailableAttributes;

        public AnnounceAttributePrompt(byte player) : base(GameMessage.AnnounceAttrib, player) { }
    }

    public sealed class AnnounceCardPrompt : DuelPrompt
    {
        public List<ulong> Opcodes;

        public AnnounceCardPrompt(byte player) : base(GameMessage.AnnounceCard, player) { }
    }

    public sealed class AnnounceNumberPrompt : DuelPrompt
    {
        public List<ulong> Options;

        public AnnounceNumberPrompt(byte player) : base(GameMessage.AnnounceNumber, player) { }
    }

    public sealed class RockPaperScissorsPrompt : DuelPrompt
    {
        public RockPaperScissorsPrompt(byte player) : base(GameMessage.RockPaperScissors, player) { }
    }
}