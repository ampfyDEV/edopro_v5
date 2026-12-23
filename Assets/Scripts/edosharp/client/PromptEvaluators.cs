using System.Collections.Generic;
using Edosharp.Core.Enums;
using Edosharp.Data;
using Edosharp.Messages;

namespace Edosharp.Client
{
    public static class PromptEvaluators
    {
        // AnnounceCard opcodes (edopro-core/ocgapi_constants.h:335-360)
        private const ulong OpcodeAdd = 0x4000000000000000UL;
        private const ulong OpcodeSub = 0x4000000100000000UL;
        private const ulong OpcodeMul = 0x4000000200000000UL;
        private const ulong OpcodeDiv = 0x4000000300000000UL;
        private const ulong OpcodeAnd = 0x4000000400000000UL;
        private const ulong OpcodeOr = 0x4000000500000000UL;
        private const ulong OpcodeNeg = 0x4000000600000000UL;
        private const ulong OpcodeNot = 0x4000000700000000UL;
        private const ulong OpcodeBand = 0x4000000800000000UL;
        private const ulong OpcodeBor = 0x4000000900000000UL;
        private const ulong OpcodeBnot = 0x4000001000000000UL;
        private const ulong OpcodeBxor = 0x4000001100000000UL;
        private const ulong OpcodeLshift = 0x4000001200000000UL;
        private const ulong OpcodeRshift = 0x4000001300000000UL;
        private const ulong OpcodeAllowAliases = 0x4000001400000000UL;
        private const ulong OpcodeAllowTokens = 0x4000001500000000UL;
        private const ulong OpcodeIsCode = 0x4000010000000000UL;
        private const ulong OpcodeIsSetcard = 0x4000010100000000UL;
        private const ulong OpcodeIsType = 0x4000010200000000UL;
        private const ulong OpcodeIsRace = 0x4000010300000000UL;
        private const ulong OpcodeIsAttribute = 0x4000010400000000UL;
        private const ulong OpcodeGetCode = 0x4000010500000000UL;
        private const ulong OpcodeGetType = 0x4000010700000000UL;
        private const ulong OpcodeGetRace = 0x4000010800000000UL;
        private const ulong OpcodeGetAttribute = 0x4000010900000000UL;

        private const uint CardMarineDolphin = 78734254u;
        private const uint CardTwinkleMoss = 13857930u;

        // ─── AnnounceCard (playerop.cpp:1007-1070) ───────────────────────────

        public static bool IsDeclarable(Card card, IReadOnlyList<ulong> opcodes)
        {
            if (card == null || card.Id == 0) return false;
            if (opcodes == null || opcodes.Count == 0) return true;

            var stack = new Stack<long>(opcodes.Count);
            bool allowAliases = false;
            bool allowTokens = false;

            foreach (ulong op in opcodes)
            {
                switch (op)
                {
                    case OpcodeAdd: Binary(stack, (a, b) => a + b); break;
                    case OpcodeSub: Binary(stack, (a, b) => a - b); break;
                    case OpcodeMul: Binary(stack, (a, b) => a * b); break;
                    case OpcodeDiv: Binary(stack, (a, b) => b != 0 ? a / b : 0); break;
                    case OpcodeAnd: Binary(stack, (a, b) => (a != 0 && b != 0) ? 1L : 0L); break;
                    case OpcodeOr: Binary(stack, (a, b) => (a != 0 || b != 0) ? 1L : 0L); break;
                    case OpcodeNeg: Unary(stack, v => -v); break;
                    case OpcodeNot: Unary(stack, v => v == 0 ? 1L : 0L); break;
                    case OpcodeBand: Binary(stack, (a, b) => a & b); break;
                    case OpcodeBor: Binary(stack, (a, b) => a | b); break;
                    case OpcodeBxor: Binary(stack, (a, b) => a ^ b); break;
                    case OpcodeBnot: Unary(stack, v => ~v); break;
                    case OpcodeLshift: Binary(stack, (a, b) => a << (int)b); break;
                    case OpcodeRshift: Binary(stack, (a, b) => a >> (int)b); break;

                    case OpcodeIsCode: Unary(stack, v => card.Id == unchecked((uint)v) ? 1L : 0L); break;
                    case OpcodeIsType: Unary(stack, v => (card.Type & v) != 0 ? 1L : 0L); break;
                    case OpcodeIsRace: Unary(stack, v => ((long)card.Race & v) != 0 ? 1L : 0L); break;
                    case OpcodeIsAttribute: Unary(stack, v => (card.Attribute & v) != 0 ? 1L : 0L); break;

                    case OpcodeGetCode: stack.Push(card.Id); break;
                    case OpcodeGetType: stack.Push(card.Type); break;
                    case OpcodeGetRace: stack.Push(unchecked((long)card.Race)); break;
                    case OpcodeGetAttribute: stack.Push(card.Attribute); break;

                    case OpcodeIsSetcard:
                        if (stack.Count >= 1)
                        {
                            int setCode = (int)stack.Pop();
                            ushort setType = (ushort)(setCode & 0xFFF);
                            ushort setSub = (ushort)(setCode & 0xF000);
                            bool match = false;
                            if (card.Setcodes != null)
                            {
                                foreach (ushort sc in card.Setcodes)
                                {
                                    if ((sc & 0xFFF) == setType && (sc & 0xF000 & setSub) == setSub)
                                    {
                                        match = true;
                                        break;
                                    }
                                }
                            }
                            stack.Push(match ? 1L : 0L);
                        }
                        break;

                    case OpcodeAllowAliases: allowAliases = true; break;
                    case OpcodeAllowTokens: allowTokens = true; break;

                    default:
                        stack.Push(unchecked((long)op));
                        break;
                }
            }

            if (stack.Count != 1 || stack.Peek() == 0)
                return false;

            if (card.Id == CardMarineDolphin || card.Id == CardTwinkleMoss)
                return true;

            bool aliasOk = allowAliases || card.Alias == 0;
            uint monsterToken = (uint)(CardType.Monster | CardType.Token);
            bool tokenOk = allowTokens || (card.Type & monsterToken) != monsterToken;
            return aliasOk && tokenOk;
        }

        public static List<Card> FilterDeclarable(IEnumerable<Card> allCards, IReadOnlyList<ulong> opcodes)
        {
            var result = new List<Card>();
            foreach (var card in allCards)
                if (IsDeclarable(card, opcodes))
                    result.Add(card);
            return result;
        }

        private static void Binary(Stack<long> s, System.Func<long, long, long> fn)
        {
            if (s.Count < 2) return;
            long rhs = s.Pop();
            long lhs = s.Pop();
            s.Push(fn(lhs, rhs));
        }

        private static void Unary(Stack<long> s, System.Func<long, long> fn)
        {
            if (s.Count < 1) return;
            s.Push(fn(s.Pop()));
        }

        // ─── SelectSum (playerop.cpp:771-868) ────────────────────────────────

        public static bool IsValidSumSelection(SelectSumPrompt prompt, IReadOnlyList<int> selectedIndices)
        {
            if (selectedIndices == null) return false;
            int count = selectedIndices.Count;

            var oparams = new List<uint>(prompt.MustSelect.Count + count);
            foreach (var m in prompt.MustSelect)
                oparams.Add(m.SumParam);

            var seen = new HashSet<int>();
            foreach (int idx in selectedIndices)
            {
                if (idx < 0 || idx >= prompt.Selectable.Count || !seen.Add(idx))
                    return false;
                oparams.Add(prompt.Selectable[idx].SumParam);
            }

            int target = (int)prompt.TargetSum;
            if (!prompt.AllowOverflow)
            {
                if (count < prompt.Min || count > prompt.Max)
                    return false;
                return CheckExactSum(oparams, 0, target);
            }
            else
            {
                int sum = 0, mx = 0, mn = int.MaxValue;
                foreach (uint op in oparams)
                {
                    int o1 = (int)(op & 0xFFFF);
                    int o2 = (int)(op >> 16);
                    int ms = (o2 > 0 && o2 < o1) ? o2 : o1;
                    sum += ms;
                    mx += (o2 > o1) ? o2 : o1;
                    if (ms < mn) mn = ms;
                }
                return mx >= target && (sum - mn) < target;
            }
        }

        private static bool CheckExactSum(List<uint> oparams, int index, int acc)
        {
            if (acc == 0 || index == oparams.Count)
                return false;
            int o1 = (int)(oparams[index] & 0xFFFF);
            int o2 = (int)(oparams[index] >> 16);
            if (index == oparams.Count - 1)
                return acc == o1 || acc == o2;
            return (acc > o1 && CheckExactSum(oparams, index + 1, acc - o1))
                || (o2 > 0 && acc > o2 && CheckExactSum(oparams, index + 1, acc - o2));
        }

        /// <summary>
        /// Backtracking helper to find a valid SelectSum combination (useful for auto-responders/tests).
        /// </summary>
        public static bool TryFindFirstValidSum(SelectSumPrompt prompt, out List<uint> indices)
        {
            var current = new List<int>();
            int maxPick = prompt.AllowOverflow ? prompt.Selectable.Count : (int)prompt.Max;

            bool Search(int start)
            {
                if (current.Count > 0 && IsValidSumSelection(prompt, current))
                    return true;
                if (current.Count >= maxPick)
                    return false;
                for (int i = start; i < prompt.Selectable.Count; i++)
                {
                    current.Add(i);
                    if (Search(i + 1)) return true;
                    current.RemoveAt(current.Count - 1);
                }
                return false;
            }

            if (Search(0))
            {
                indices = new List<uint>(current.Count);
                foreach (int idx in current) indices.Add((uint)idx);
                return true;
            }
            indices = null;
            return false;
        }

        // ─── SelectTribute (playerop.cpp:688-701) ────────────────────────────

        public static bool IsValidTributeSelection(SelectTributePrompt prompt, IReadOnlyList<int> selectedIndices)
        {
            if (selectedIndices == null || selectedIndices.Count > prompt.Max)
                return false;

            var seen = new HashSet<int>();
            int total = 0;
            foreach (int idx in selectedIndices)
            {
                if (idx < 0 || idx >= prompt.Cards.Count || !seen.Add(idx))
                    return false;
                total += prompt.Cards[idx].ReleaseParam;
            }
            return total >= prompt.Min;
        }

        // ─── SelectCounter (playerop.cpp:756-768) ────────────────────────────

        public static bool IsValidCounterSelection(SelectCounterPrompt prompt, IReadOnlyList<short> counts)
        {
            if (counts == null || counts.Count != prompt.Cards.Count)
                return false;

            int sum = 0;
            for (int i = 0; i < counts.Count; i++)
            {
                if (counts[i] < 0 || counts[i] > prompt.Cards[i].AvailableCount)
                    return false;
                sum += counts[i];
            }
            return sum == prompt.Count;
        }
    }
}