using System;

namespace Edosharp.Core.Enums
{
    [Flags]
    public enum DuelFlag : ulong
    {
        None = 0,
        TestMode = 0x01,
        AttackFirstTurn = 0x02,
        UseTrapsInNewChain = 0x04,
        SixStepBattleStep = 0x08,
        PseudoShuffle = 0x10,
        TriggerWhenPrivateKnowledge = 0x20,
        SimpleAi = 0x40,
        Relay = 0x80,
        OcgObsoleteIgnition = 0x100,
        FirstTurnDraw = 0x200,
        OneFaceupField = 0x400,
        PZone = 0x800,
        SeparatePZone = 0x1000,
        EMZone = 0x2000,
        FsxMMZone = 0x4000,
        TrapMonstersNotUseZone = 0x8000,
        ReturnToDeckTriggers = 0x10000,
        TriggerOnlyInLocation = 0x20000,
        SpSummonOnceOldNegate = 0x40000,
        CannotSummonOathOld = 0x80000,
        NoStandbyPhase = 0x100000,
        NoMainPhase2 = 0x200000,
        ThreeColumnsField = 0x400000,
        DrawUntil5 = 0x800000,
        NoHandLimit = 0x1000000,
        UnlimitedSummons = 0x2000000,
        InvertedQuickPriority = 0x4000000,
        EquipNotSentIfMissingTarget = 0x8000000,
        ZeroAtkDestroyed = 0x10000000,
        StoreAttackReplays = 0x20000000,
        SingleChainInDamageSubstep = 0x40000000,
        CanReposIfNonSumPlayer = 0x80000000,
        TcgSegocNonPublic = 0x100000000,
        TcgSegocFirstTrigger = 0x200000000,
        TcgFastEffectIgnition = 0x400000000,
        ExtraDeckRitual = 0x800000000,
        NormalSummonFaceupDef = 0x1000000000,

        ModeMR5 = PZone | EMZone | FsxMMZone | TrapMonstersNotUseZone | TriggerOnlyInLocation, // 0x2E800
        ModeSpeed = ThreeColumnsField | NoMainPhase2 | TrapMonstersNotUseZone | TriggerOnlyInLocation,
        ModeRush = ThreeColumnsField | NoMainPhase2 | NoStandbyPhase | FirstTurnDraw |
                   InvertedQuickPriority | DrawUntil5 | NoHandLimit | UnlimitedSummons |
                   TrapMonstersNotUseZone | TriggerOnlyInLocation | ExtraDeckRitual,
    }
}