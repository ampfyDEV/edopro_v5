using System;
using System.Collections.Generic;

namespace Edosharp.Core.Enums
{
    [Flags]
    public enum ExtraRule : ushort
    {
        None = 0,
        SealedDuel = 0x1,
        BoosterDuel = 0x2,
        DestinyDraw = 0x4,
        ConcentrationDuel = 0x8,
        BossDuel = 0x10,
        BattleCity = 0x20,
        DuelistKingdom = 0x40,
        DimensionDuel = 0x80,
        TurboDuel = 0x100,
        RuleOfTheDay = 0x200,
        CommandDuel = 0x400,
        DeckMaster = 0x800,
        ActionDuel = 0x1000
    }

    public static class ExtraRuleCards
    {
        private static readonly (ExtraRule Flag, uint Code)[] Map =
        {
            (ExtraRule.SealedDuel,        511005092u),
            (ExtraRule.BoosterDuel,       511005093u),
            (ExtraRule.DestinyDraw,       511004000u),
            (ExtraRule.ConcentrationDuel, 511004322u),
            (ExtraRule.BossDuel,          95000000u),
            (ExtraRule.BattleCity,        511004014u),
            (ExtraRule.DuelistKingdom,    511002621u),
            (ExtraRule.DimensionDuel,     511600002u),
            (ExtraRule.TurboDuel,         110000000u),
            (ExtraRule.RuleOfTheDay,      777777777u),
            (ExtraRule.CommandDuel,       95200000u),
            (ExtraRule.DeckMaster,        153999999u),
            (ExtraRule.ActionDuel,        151999999u),
        };

        public static List<uint> GetCardCodes(ExtraRule rules)
        {
            var codes = new List<uint>();
            if (rules == ExtraRule.None) return codes;
            foreach (var (flag, code) in Map)
                if ((rules & flag) != 0)
                    codes.Add(code);
            return codes;
        }
    }
}