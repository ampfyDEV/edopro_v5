using System.Collections.Generic;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public abstract class DuelEvent
    {
        public GameMessage Type { get; }
        protected DuelEvent(GameMessage type) => Type = type;
    }

    public sealed class SimpleEvent : DuelEvent
    {
        public SimpleEvent(GameMessage type) : base(type) { }
    }

    public sealed class StartEvent : DuelEvent
    {
        public byte PlayerType; // 0 = team 0, 1 = team 1, 0xF0|first = spectator
        public uint Lp0, Lp1;
        public ushort Deck0, Extra0, Deck1, Extra1;
        public StartEvent() : base(GameMessage.Start) { }
    }

    public sealed class WinEvent : DuelEvent
    {
        public byte Winner; // 0, 1, or 2 (draw)
        public byte Reason;
        public WinEvent() : base(GameMessage.Win) { }
    }

    public sealed class NewTurnEvent : DuelEvent
    {
        public byte Player;
        public NewTurnEvent() : base(GameMessage.NewTurn) { }
    }

    public sealed class NewPhaseEvent : DuelEvent
    {
        public DuelPhase Phase;
        public NewPhaseEvent() : base(GameMessage.NewPhase) { }
    }

    public readonly struct DrawnCard
    {
        public readonly uint Code;
        public readonly CardPosition Position;
        public DrawnCard(uint code, CardPosition pos) { Code = code; Position = pos; }
    }

    public sealed class DrawEvent : DuelEvent
    {
        public byte Player;
        public List<DrawnCard> Cards;
        public DrawEvent() : base(GameMessage.Draw) { }
    }

    public sealed class MoveEvent : DuelEvent
    {
        public uint Code;
        public LocInfo Previous;
        public LocInfo Current;
        public CardReason Reason;
        public MoveEvent() : base(GameMessage.Move) { }
    }

    public sealed class PosChangeEvent : DuelEvent
    {
        public uint Code;
        public byte Con;
        public CardLocation Loc;
        public byte Seq;
        public CardPosition PrevPos;
        public CardPosition CurrPos;
        public PosChangeEvent() : base(GameMessage.PosChange) { }
    }

    public sealed class SetEvent : DuelEvent
    {
        public uint Code;
        public LocInfo Loc;
        public SetEvent() : base(GameMessage.Set) { }
    }

    public sealed class SwapEvent : DuelEvent
    {
        public uint Code1;
        public LocInfo Loc1;
        public uint Code2;
        public LocInfo Loc2;
        public SwapEvent() : base(GameMessage.Swap) { }
    }

    public sealed class ShuffleDeckEvent : DuelEvent
    {
        public byte Player;
        public ShuffleDeckEvent() : base(GameMessage.ShuffleDeck) { }
    }

    public sealed class ShuffleCardsEvent : DuelEvent // ShuffleHand / ShuffleExtra
    {
        public byte Player;
        public List<uint> Codes;
        public ShuffleCardsEvent(GameMessage type) : base(type) { }
    }

    public sealed class ShuffleSetCardEvent : DuelEvent
    {
        public CardLocation Location;
        public List<LocInfo> From;
        public List<LocInfo> To;
        public ShuffleSetCardEvent() : base(GameMessage.ShuffleSetCard) { }
    }

    public sealed class SwapGraveDeckEvent : DuelEvent
    {
        public byte Player;
        public SwapGraveDeckEvent() : base(GameMessage.SwapGraveDeck) { }
    }

    public sealed class DeckTopEvent : DuelEvent
    {
        public byte Player;
        public uint Seq;
        public uint Code;
        public CardPosition Position;
        public DeckTopEvent() : base(GameMessage.DeckTop) { }
    }

    public sealed class LpEvent : DuelEvent // Damage, Recover, LpUpdate, PayLpCost
    {
        public byte Player;
        public uint Amount;
        public LpEvent(GameMessage type) : base(type) { }
    }

    public sealed class SummoningEvent : DuelEvent // Summoning, SpSummoning, FlipSummoning
    {
        public uint Code;
        public LocInfo Loc;
        public SummoningEvent(GameMessage type) : base(type) { }
    }

    public sealed class ChainingEvent : DuelEvent
    {
        public uint Code;
        public LocInfo Loc;
        public byte TriggerCon;
        public CardLocation TriggerLoc;
        public uint TriggerSeq;
        public ulong Description;
        public uint ChainNumber; // 1-based
        public ChainingEvent() : base(GameMessage.Chaining) { }
    }

    public sealed class ChainStepEvent : DuelEvent // Chained, ChainSolving, ChainSolved, ChainNegated, ChainDisabled
    {
        public byte ChainNumber; // 1-based
        public ChainStepEvent(GameMessage type) : base(type) { }
    }

    public sealed class AttackEvent : DuelEvent
    {
        public LocInfo Attacker;
        public LocInfo Defender; // Defender.Loc == None means direct attack
        public AttackEvent() : base(GameMessage.Attack) { }
    }

    public sealed class BattleEvent : DuelEvent
    {
        public LocInfo Attacker;
        public uint AttackerAtk, AttackerDef;
        public bool AttackerDestroyed;
        public LocInfo Defender;
        public uint DefenderAtk, DefenderDef;
        public bool DefenderDestroyed;
        public BattleEvent() : base(GameMessage.Battle) { }
    }

    public sealed class CardPairEvent : DuelEvent // Equip, CardTarget, CancelTarget
    {
        public LocInfo Source;
        public LocInfo Target;
        public CardPairEvent(GameMessage type) : base(type) { }
    }

    public sealed class CounterEvent : DuelEvent // AddCounter, RemoveCounter
    {
        public ushort CounterType;
        public byte Con;
        public CardLocation Loc;
        public byte Seq;
        public ushort Count;
        public CounterEvent(GameMessage type) : base(type) { }
    }

    public sealed class ConfirmCardsEvent : DuelEvent // ConfirmCards, ConfirmDecktop, ConfirmExtratop
    {
        public byte Player;
        public List<CardRef> Cards;
        public ConfirmCardsEvent(GameMessage type) : base(type) { }
    }

    public sealed class TossEvent : DuelEvent // TossCoin, TossDice
    {
        public byte Player;
        public List<byte> Results; // Coin: 0=tails, 1=heads; Dice: 1..6
        public TossEvent(GameMessage type) : base(type) { }
    }

    public sealed class HintEvent : DuelEvent
    {
        public HintType HintType;
        public byte Player;
        public ulong Data;
        public HintEvent() : base(GameMessage.Hint) { }
    }

    public sealed class CardHintEvent : DuelEvent
    {
        public LocInfo Loc;
        public CardHintType HintType;
        public ulong Value;
        public CardHintEvent() : base(GameMessage.CardHint) { }
    }

    public sealed class PlayerHintEvent : DuelEvent
    {
        public byte Player;
        public PlayerHintType HintType;
        public ulong Value;
        public PlayerHintEvent() : base(GameMessage.PlayerHint) { }
    }

    public sealed class FieldDisabledEvent : DuelEvent
    {
        public uint DisabledMask;
        public FieldDisabledEvent() : base(GameMessage.FieldDisabled) { }
    }

    public sealed class RemoveCardsEvent : DuelEvent
    {
        public List<LocInfo> Cards;
        public RemoveCardsEvent() : base(GameMessage.RemoveCards) { }
    }

    public sealed class CardQueryData
    {
        public QueryFlags Flags;
        public uint Code;
        public CardPosition Position;
        public uint Alias;
        public CardType Type;
        public uint Level;
        public uint Rank;
        public uint Attribute;
        public ulong Race;
        public int Attack;
        public int Defense;
        public int BaseAttack;
        public int BaseDefense;
        public CardReason Reason;
        public uint Cover;
        public LocInfo ReasonCard;
        public LocInfo EquipCard;
        public List<LocInfo> Targets;
        public List<uint> Overlays;
        public List<uint> Counters; // low 16 = counter type, high 16 = count
        public byte Owner;
        public uint Status;
        public bool IsPublic;
        public uint LScale;
        public uint RScale;
        public uint Link;
        public uint LinkMarker;
        public bool IsHidden;
    }

    public sealed class UpdateCardEvent : DuelEvent
    {
        public byte Con;
        public CardLocation Loc;
        public byte Seq;
        public CardQueryData Card; // null if empty slot
        public UpdateCardEvent() : base(GameMessage.UpdateCard) { }
    }

    public sealed class UpdateDataEvent : DuelEvent
    {
        public byte Con;
        public CardLocation Loc;
        public List<CardQueryData> Cards; // null entries = empty slots
        public UpdateDataEvent() : base(GameMessage.UpdateData) { }
    }

    public sealed class CardLocationsEvent : DuelEvent // BecomeTarget, CardSelected
    {
        public List<LocInfo> Cards;
        public CardLocationsEvent(GameMessage type) : base(type) { }
    }

    public sealed class RandomSelectedEvent : DuelEvent
    {
        public byte Player;
        public List<LocInfo> Cards;
        public RandomSelectedEvent() : base(GameMessage.RandomSelected) { }
    }

    public sealed class MissedEffectEvent : DuelEvent
    {
        public LocInfo Loc;
        public uint Code;
        public MissedEffectEvent() : base(GameMessage.MissedEffect) { }
    }

    public sealed class HandResultEvent : DuelEvent // In-duel RPS (1=Scissors, 2=Rock, 3=Paper)
    {
        public byte Player0Choice;
        public byte Player1Choice;
        public HandResultEvent() : base(GameMessage.HandResult) { }
    }

    public sealed class MatchKillEvent : DuelEvent
    {
        public uint CardCode;
        public MatchKillEvent() : base(GameMessage.MatchKill) { }
    }

    public sealed class TagSwapEvent : DuelEvent
    {
        public byte Player;
        public uint MainDeckCount;
        public uint ExtraDeckCount;
        public uint ExtraPendulumCount;
        public uint TopDeckCode;
        public List<DrawnCard> Hand;
        public List<DrawnCard> Extra;
        public TagSwapEvent() : base(GameMessage.TagSwap) { }
    }
}