using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public enum IdleAction : ushort
    {
        Summon = 0,
        SpSummon = 1,
        Reposition = 2,
        MonsterSet = 3,
        SpellSet = 4,
        Activate = 5,
        ToBattlePhase = 6,
        ToEndPhase = 7,
        ShuffleHand = 8
    }

    public enum BattleAction : ushort
    {
        Activate = 0,
        Attack = 1,
        ToMainPhase2 = 2,
        ToEndPhase = 3
    }

    public readonly struct PlaceSelection
    {
        public readonly byte Player;
        public readonly CardLocation Location; // MonsterZone (0x4) or SpellZone (0x8)
        public readonly byte Sequence;         // 0..6 for MZone, 0..7 for SZone

        public PlaceSelection(byte player, CardLocation location, byte sequence)
        {
            Player = player;
            Location = location;
            Sequence = sequence;
        }
    }

    public static class ResponseBuilder
    {

        public static byte[] IdleCmd(IdleAction action, ushort index = 0) =>
            Int32((index << 16) | (int)action);


        public static byte[] BattleCmd(BattleAction action, ushort index = 0) =>
            Int32((index << 16) | (int)action);

        public static byte[] YesNo(bool yes) => Int32(yes ? 1 : 0);


        public static byte[] Option(int index) => Int32(index);


        public static byte[] Chain(int index) => Int32(index);
        public static byte[] DeclineChain() => Int32(-1);

        public static byte[] CancelSelection() => Int32(-1);

        public static byte[] SelectCards(IReadOnlyList<uint> indices)
        {
            var buf = new byte[8 + indices.Count * 4];
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0, 4), 0); // type 0 = uint32 indices
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), (uint)indices.Count);
            for (int i = 0; i < indices.Count; i++)
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(8 + i * 4, 4), indices[i]);
            return buf;
        }


        public static byte[] SelectUnselectFinish() => Int32(-1);

        public static byte[] SelectUnselectIndex(int index)
        {
            var buf = new byte[8];
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0, 4), 1);
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(4, 4), index);
            return buf;
        }

        public static byte[] SelectPlaces(params PlaceSelection[] places)
        {
            var buf = new byte[places.Length * 3];
            for (int i = 0; i < places.Length; i++)
            {
                buf[i * 3] = places[i].Player;
                buf[i * 3 + 1] = (byte)places[i].Location;
                buf[i * 3 + 2] = places[i].Sequence;
            }
            return buf;
        }


        public static byte[] SelectPosition(CardPosition position) => Int32((int)position);


        public static byte[] SelectCounters(IReadOnlyList<short> countsPerCard)
        {
            var buf = new byte[countsPerCard.Count * 2];
            for (int i = 0; i < countsPerCard.Count; i++)
                BinaryPrimitives.WriteInt16LittleEndian(buf.AsSpan(i * 2, 2), countsPerCard[i]);
            return buf;
        }


        public static byte[] SortDefault() => new[] { unchecked((byte)(sbyte)-1) };

        public static byte[] SortOrder(IReadOnlyList<sbyte> order)
        {
            var buf = new byte[order.Count];
            for (int i = 0; i < order.Count; i++)
                buf[i] = unchecked((byte)order[i]);
            return buf;
        }


        public static byte[] AnnounceRace(ulong raceMask)
        {
            var buf = new byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(buf, raceMask);
            return buf;
        }

        public static byte[] AnnounceAttribute(uint attributeMask)
        {
            var buf = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(buf, attributeMask);
            return buf;
        }

        public static byte[] AnnounceCard(uint cardCode) => Int32(unchecked((int)cardCode));

        public static byte[] RockPaperScissors(byte choice) => Int32(choice);

        private static byte[] Int32(int value)
        {
            var buf = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(buf, value);
            return buf;
        }
    }
}