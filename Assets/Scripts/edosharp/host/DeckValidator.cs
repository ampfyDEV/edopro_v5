using System;
using System.Collections.Generic;
using Edosharp.Core.Enums;
using Edosharp.Data;

namespace Edosharp.Host
{
    public enum AllowedCards : byte
    {
        OcgOnly = 0,
        TcgOnly = 1,
        OcgTcg = 2,
        WithPrerelease = 3,
        Any = 4
    }

    public readonly struct DeckBoundary
    {
        public readonly int Min;
        public readonly int Max;

        public DeckBoundary(int min, int max)
        {
            Min = min;
            Max = max;
        }

        public bool IsOutOfBounds(int count) => count < Min || count > Max;
    }

    public sealed class DeckLimits
    {
        public DeckBoundary Main { get; set; } = new DeckBoundary(40, 60);
        public DeckBoundary Extra { get; set; } = new DeckBoundary(0, 15);
        public DeckBoundary Side { get; set; } = new DeckBoundary(0, 15);

        public static DeckLimits Standard => new DeckLimits();
        public static DeckLimits Speed => new DeckLimits
        {
            Main = new DeckBoundary(20, 30),
            Extra = new DeckBoundary(0, 5),
            Side = new DeckBoundary(0, 5)
        };
    }

    public enum DeckErrorType
    {
        None = 0,
        CardUnknown,
        BadMainCount,
        BadExtraCount,
        BadSideCount,
        TooManySkills,
        TooManyLegends,
        ForbiddenType,
        MoreThanThree,
        CardUnofficial,
        CardTcgOnly,
        CardOcgOnly,
        CardBanlisted
    }

    public readonly struct DeckValidationResult
    {
        public static readonly DeckValidationResult Ok = new DeckValidationResult(DeckErrorType.None, 0, 0, 0, 0);

        public readonly DeckErrorType Error;
        public readonly uint CardCode;
        public readonly int Got;
        public readonly int Min;
        public readonly int Max;

        public bool IsValid => Error == DeckErrorType.None;

        public DeckValidationResult(DeckErrorType error, uint cardCode = 0, int got = 0, int min = 0, int max = 0)
        {
            Error = error;
            CardCode = cardCode;
            Got = got;
            Min = min;
            Max = max;
        }

        public override string ToString() => Error switch
        {
            DeckErrorType.None => "Valid",
            DeckErrorType.BadMainCount or DeckErrorType.BadExtraCount or DeckErrorType.BadSideCount
                => $"{Error}: got {Got} (allowed {Min}-{Max})",
            _ => CardCode != 0 ? $"{Error} (card {CardCode})" : Error.ToString()
        };
    }

    public static class DeckValidator
    {
        /// <summary>
        /// Normalizes a raw Deck (Multirole: Context.cpp:167-223):
        /// drops tokens, routes Extra Deck types (including Rush Rituals) to Extra, and reports any unknown card code.
        /// </summary>
        public static Deck Normalize(Deck raw, DuelFlag flags, out uint unknownCard)
        {
            uint unknown = 0;
            var main = new List<uint>();
            var extra = new List<uint>();
            var side = new List<uint>();

            void ClassifyMainOrExtra(List<uint> source)
            {
                foreach (uint code in source)
                {
                    if (!CardDatabase.TryGetCard(code, out var card))
                    {
                        unknown = code;
                        continue;
                    }
                    if (card.HasType(CardType.Token))
                        continue;

                    if (IsExtraDeckCard(card, flags))
                        extra.Add(code);
                    else
                        main.Add(code);
                }
            }

            ClassifyMainOrExtra(raw.Main);
            ClassifyMainOrExtra(raw.Extra);

            foreach (uint code in raw.Side)
            {
                if (!CardDatabase.TryGetCard(code, out var card))
                {
                    unknown = code;
                    continue;
                }
                if (card.HasType(CardType.Token))
                    continue;
                side.Add(code);
            }

            unknownCard = unknown;
            return new Deck(main, extra, side);
        }
        public static bool IsExtraDeckCard(Card card, DuelFlag flags)
        {
            if (card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz))
                return true;
            // Link Spells exist, so require Monster + Link
            if (card.HasType(CardType.Link) && card.HasType(CardType.Monster))
                return true;
            // Rush Duel places Ritual Monsters in the Extra Deck
            if ((flags & DuelFlag.ExtraDeckRitual) != 0 &&
                card.HasType(CardType.Ritual) && card.HasType(CardType.Monster))
                return true;
            return false;
        }

        /// <summary>
        /// Full Multirole deck validation (Context.cpp:225-416).
        /// </summary>
        public static DeckValidationResult Validate(
            Deck deck,
            DeckLimits limits,
            AllowedCards allowed,
            CardType forbiddenTypes,
            Banlist banlist,
            bool dontCheckDeckContent = false)
        {
            limits ??= DeckLimits.Standard;

            // 1. Verify all cards exist in CardDatabase
            foreach (var pile in new[] { deck.Main, deck.Extra, deck.Side })
                foreach (uint code in pile)
                    if (!CardDatabase.TryGetCard(code, out _))
                        return new DeckValidationResult(DeckErrorType.CardUnknown, code);

            // 2. Count Skills in Main (excluded from Main Deck size bounds)
            int skillsCount = 0;
            foreach (uint code in deck.Main)
                if (CardDatabase.TryGetCard(code, out var c) && c.HasType(CardType.Skill))
                    skillsCount++;

            int mainCount = deck.Main.Count - skillsCount;
            if (limits.Main.IsOutOfBounds(mainCount))
                return new DeckValidationResult(DeckErrorType.BadMainCount, got: mainCount, min: limits.Main.Min, max: limits.Main.Max);
            if (limits.Extra.IsOutOfBounds(deck.Extra.Count))
                return new DeckValidationResult(DeckErrorType.BadExtraCount, got: deck.Extra.Count, min: limits.Extra.Min, max: limits.Extra.Max);
            if (limits.Side.IsOutOfBounds(deck.Side.Count))
                return new DeckValidationResult(DeckErrorType.BadSideCount, got: deck.Side.Count, min: limits.Side.Min, max: limits.Side.Max);

            if (dontCheckDeckContent)
                return DeckValidationResult.Ok;

            // 3. Max 1 Skill
            if (skillsCount > 1)
                return new DeckValidationResult(DeckErrorType.TooManySkills);

            // 4. Max 1 Rush Legend per Monster/Spell/Trap across Main + Extra (unaliased)
            CardType seenLegends = 0;
            foreach (var pile in new[] { deck.Main, deck.Extra })
            {
                foreach (uint code in pile)
                {
                    if (!CardDatabase.TryGetCard(code, out var card)) continue;
                    if (((CardFormat)card.Ot & CardFormat.Legend) == 0) continue;

                    var kind = (CardType)(card.Type & (uint)(CardType.Monster | CardType.Spell | CardType.Trap));
                    if ((kind & seenLegends) != 0)
                        return new DeckValidationResult(DeckErrorType.TooManyLegends, code);
                    seenLegends |= kind;
                }
            }

            // 5. Build unaliased counts + check forbidden types before aliasing
            var rawCounts = new Dictionary<uint, int>();
            foreach (var pile in new[] { deck.Main, deck.Extra, deck.Side })
            {
                foreach (uint code in pile)
                {
                    rawCounts[code] = rawCounts.TryGetValue(code, out int n) ? n + 1 : 1;
                    if (forbiddenTypes != 0 && CardDatabase.TryGetCard(code, out var card) && card.HasType(forbiddenTypes))
                        return new DeckValidationResult(DeckErrorType.ForbiddenType, code);
                }
            }

            // 6. Merge aliased card counts
            var aliasedCounts = new Dictionary<uint, int>();
            var aliases = new Dictionary<uint, uint>();
            foreach (var kv in rawCounts)
            {
                uint code = kv.Key;
                uint alias = CardDatabase.TryGetCard(code, out var card) ? card.Alias : 0;
                uint key = alias != 0 ? alias : code;
                if (alias != 0) aliases[code] = alias;
                aliasedCounts[key] = aliasedCounts.TryGetValue(key, out int n) ? n + kv.Value : kv.Value;
            }

            // 7. Per-card checks (3-copy limit, scope, banlist)
            foreach (uint code in rawCounts.Keys)
            {
                uint alias = aliases.TryGetValue(code, out uint a) ? a : 0;
                int totalCount = aliasedCounts[alias != 0 ? alias : code];

                if (totalCount > 3)
                    return new DeckValidationResult(DeckErrorType.MoreThanThree, code);

                CardDatabase.TryGetCard(code, out var card);
                var scope = (CardFormat)card.Ot;

                if (IsUnofficialViolation(scope, allowed))
                    return new DeckValidationResult(DeckErrorType.CardUnofficial, code);
                if (allowed == AllowedCards.OcgOnly && (scope & CardFormat.Ocg) == 0)
                    return new DeckValidationResult(DeckErrorType.CardTcgOnly, code);
                if (allowed == AllowedCards.TcgOnly && (scope & CardFormat.Tcg) == 0)
                    return new DeckValidationResult(DeckErrorType.CardOcgOnly, code);
                if (banlist != null && !banlist.IsAllowed(code, totalCount, alias))
                    return new DeckValidationResult(DeckErrorType.CardBanlisted, code);
            }

            return DeckValidationResult.Ok;
        }

        private static bool IsUnofficialViolation(CardFormat scope, AllowedCards allowed) => allowed switch
        {
            AllowedCards.OcgOnly or AllowedCards.TcgOnly or AllowedCards.OcgTcg => scope > CardFormat.OcgTcg,
            AllowedCards.WithPrerelease => (scope & ~CardFormat.Official) != 0 || (scope & CardFormat.Official) == 0,
            _ => false
        };
    }
}