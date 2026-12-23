using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public readonly struct QueryRequest
    {
        public readonly bool IsSingle;
        public readonly byte Con;
        public readonly CardLocation Loc;
        public readonly uint Seq;
        public readonly uint Flags;

        private QueryRequest(bool isSingle, byte con, CardLocation loc, uint seq, uint flags)
        {
            IsSingle = isSingle;
            Con = con;
            Loc = loc;
            Seq = seq;
            Flags = flags;
        }

        public static QueryRequest Single(byte con, CardLocation loc, uint seq, uint flags) =>
            new QueryRequest(true, con, loc, seq, flags);

        public static QueryRequest Location(byte con, CardLocation loc, uint flags) =>
            new QueryRequest(false, con, loc, 0, flags);
    }

    public static class CardQuery
    {
        public const uint FlagsDeck = 0x1181FFF;
        public const uint FlagsHand = 0x3781FFF;
        public const uint FlagsMZone = 0x3981FFF;
        public const uint FlagsSZone = 0x3F81FFF;
        public const uint FlagsExtra = 0x381FFF;
        public const uint FlagsGrave = 0x381FFF;
        public const uint FlagsSingle = 0x3F81FFF;

        public static List<QueryRequest> GetPreQueries(byte[] msg)
        {
            var reqs = new List<QueryRequest>();
            switch (CoreMessage.GetMessageType(msg))
            {
                case GameMessage.SelectBattleCmd:
                case GameMessage.SelectIdleCmd:
                    AddBothTeams(reqs, CardLocation.Hand, FlagsHand);
                    AddBothTeams(reqs, CardLocation.MonsterZone, FlagsMZone);
                    AddBothTeams(reqs, CardLocation.SpellZone, FlagsSZone);
                    break;

                case GameMessage.SelectChain:
                case GameMessage.NewTurn:
                    AddBothTeams(reqs, CardLocation.MonsterZone, FlagsMZone);
                    AddBothTeams(reqs, CardLocation.SpellZone, FlagsSZone);
                    break;

                case GameMessage.FlipSummoning:
                    {
                        int pos = 5;
                        var loc = LocInfo.Read(msg, ref pos);
                        reqs.Add(QueryRequest.Single(loc.Con, loc.Loc, loc.Seq, FlagsSingle));
                        break;
                    }
            }
            return reqs;
        }

        public static List<QueryRequest> GetPostQueries(byte[] msg)
        {
            var reqs = new List<QueryRequest>();
            switch (CoreMessage.GetMessageType(msg))
            {
                case GameMessage.ShuffleHand:
                case GameMessage.Draw:
                    reqs.Add(QueryRequest.Location(msg[1], CardLocation.Hand, FlagsHand));
                    break;

                case GameMessage.ShuffleExtra:
                    reqs.Add(QueryRequest.Location(msg[1], CardLocation.Extra, FlagsExtra));
                    break;

                case GameMessage.SwapGraveDeck:
                    reqs.Add(QueryRequest.Location(msg[1], CardLocation.Grave, FlagsGrave));
                    break;

                case GameMessage.ReverseDeck:
                    AddBothTeams(reqs, CardLocation.Deck, FlagsDeck);
                    break;

                case GameMessage.ShuffleSetCard:
                    AddBothTeams(reqs, (CardLocation)msg[1], 0x3181FFF);
                    break;

                case GameMessage.DamageStepStart:
                case GameMessage.DamageStepEnd:
                    AddBothTeams(reqs, CardLocation.MonsterZone, FlagsMZone);
                    break;

                case GameMessage.Summoned:
                case GameMessage.SpSummoned:
                case GameMessage.FlipSummoned:
                    AddBothTeams(reqs, CardLocation.MonsterZone, FlagsMZone);
                    AddBothTeams(reqs, CardLocation.SpellZone, FlagsSZone);
                    break;

                case GameMessage.NewPhase:
                case GameMessage.Chained:
                    AddBothTeams(reqs, CardLocation.MonsterZone, FlagsMZone);
                    AddBothTeams(reqs, CardLocation.SpellZone, FlagsSZone);
                    AddBothTeams(reqs, CardLocation.Hand, FlagsHand);
                    break;

                case GameMessage.ChainEnd:
                    AddBothTeams(reqs, CardLocation.Deck, FlagsDeck);
                    AddBothTeams(reqs, CardLocation.MonsterZone, FlagsMZone);
                    AddBothTeams(reqs, CardLocation.SpellZone, FlagsSZone);
                    AddBothTeams(reqs, CardLocation.Hand, FlagsHand);
                    break;

                case GameMessage.Move:
                    {
                        int pos = 5;
                        var prev = LocInfo.Read(msg, ref pos);
                        var curr = LocInfo.Read(msg, ref pos);
                        if ((prev.Con != curr.Con || prev.Loc != curr.Loc) &&
                            curr.Loc != CardLocation.None && (curr.Loc & CardLocation.Overlay) == 0)
                        {
                            reqs.Add(QueryRequest.Single(curr.Con, curr.Loc, curr.Seq, FlagsSingle));
                        }
                        break;
                    }

                case GameMessage.PosChange:
                    {
                        byte con = msg[5];
                        var loc = (CardLocation)msg[6];
                        byte seq = msg[7];
                        var prevPos = (CardPosition)msg[8];
                        var currPos = (CardPosition)msg[9];
                        if ((prevPos & CardPosition.FaceDown) != 0 && (currPos & CardPosition.FaceUp) != 0)
                            reqs.Add(QueryRequest.Single(con, loc, seq, FlagsSingle));
                        break;
                    }

                case GameMessage.Swap:
                    {
                        int pos = 5;
                        var prev = LocInfo.Read(msg, ref pos);
                        pos += 4; // skip second card code
                        var curr = LocInfo.Read(msg, ref pos);
                        reqs.Add(QueryRequest.Single(prev.Con, prev.Loc, prev.Seq, FlagsSingle));
                        reqs.Add(QueryRequest.Single(curr.Con, curr.Loc, curr.Seq, FlagsSingle));
                        break;
                    }

                case GameMessage.TagSwap:
                    {
                        byte player = msg[1];
                        reqs.Add(QueryRequest.Location(player, CardLocation.Deck, FlagsDeck));
                        reqs.Add(QueryRequest.Location(player, CardLocation.Extra, FlagsExtra));
                        reqs.Add(QueryRequest.Location(player, CardLocation.Hand, FlagsHand));
                        AddBothTeams(reqs, CardLocation.MonsterZone, 0x3181FFF);
                        AddBothTeams(reqs, CardLocation.SpellZone, 0x3781FFF);
                        break;
                    }

                case GameMessage.ReloadField:
                    AddBothTeams(reqs, CardLocation.Extra, FlagsExtra);
                    break;
            }
            return reqs;
        }

        private static void AddBothTeams(List<QueryRequest> reqs, CardLocation loc, uint flags)
        {
            reqs.Add(QueryRequest.Location(0, loc, flags));
            reqs.Add(QueryRequest.Location(1, loc, flags));
        }

        /// <summary>
        /// Filters an OCG_DuelQuery buffer (single card) for either its owner or opponent/spectators.
        /// </summary>
        public static byte[] StripSingleQuery(byte[] fullBuf, bool forOpponent)
        {
            if (fullBuf == null || fullBuf.Length < 2)
                return new byte[2]; // empty card slot (uint16 0)

            using var output = new MemoryStream(fullBuf.Length);
            int pos = 0;
            WriteFilteredCard(fullBuf, ref pos, forOpponent, output);
            return output.ToArray();
        }

        /// <summary>
        /// Filters an OCG_DuelQueryLocation buffer ([uint32 payloadLen][cards...]) for owner or opponent/spectators.
        /// </summary>
        public static byte[] StripLocationQuery(byte[] fullBuf, bool forOpponent)
        {
            if (fullBuf == null || fullBuf.Length < 4)
                return new byte[4]; // uint32 payload length = 0

            uint payloadLen = BinaryPrimitives.ReadUInt32LittleEndian(fullBuf.AsSpan(0, 4));
            int end = Math.Min(fullBuf.Length, 4 + (int)payloadLen);

            using var output = new MemoryStream(fullBuf.Length);
            output.Write(new byte[4], 0, 4); // placeholder for filtered payload length

            int pos = 4;
            while (pos < end)
                WriteFilteredCard(fullBuf, ref pos, forOpponent, output);

            byte[] result = output.ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0, 4), (uint)(result.Length - 4));
            return result;
        }

        // Each card is either uint16(0) for an empty zone, or chunks of [uint16 size][uint32 flag][payload]
        // ending with QueryFlags.End (size = 4).
        private static void WriteFilteredCard(byte[] buf, ref int pos, bool forOpponent, MemoryStream output)
        {
            if (pos + 2 > buf.Length)
                return;

            ushort firstSize = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(pos, 2));
            if (firstSize == 0)
            {
                output.Write(buf, pos, 2);
                pos += 2;
                return;
            }

            // Pass 1: find card end and visibility flags (IsPublic, Position, IsHidden)
            int cardStart = pos;
            bool isPublicField = false;
            bool isFaceUp = false;
            bool isHiddenField = false;

            while (pos + 2 <= buf.Length)
            {
                ushort size = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(pos, 2));
                pos += 2;
                if (size == 0)
                    break;

                int nextPos = pos + size;
                var flag = (QueryFlags)BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(pos, 4));
                var payload = buf.AsSpan(pos + 4, size - 4);
                pos = nextPos;

                if (flag == QueryFlags.IsPublic && payload.Length >= 1)
                    isPublicField = payload[0] != 0;
                else if (flag == QueryFlags.Position && payload.Length >= 4)
                    isFaceUp = ((CardPosition)BinaryPrimitives.ReadUInt32LittleEndian(payload) & CardPosition.FaceUp) != 0;
                else if (flag == QueryFlags.IsHidden && payload.Length >= 1)
                    isHiddenField = payload[0] != 0;
                else if (flag == QueryFlags.End)
                    break;
            }

            int cardEnd = pos;
            bool cardIsPublic = isPublicField || isFaceUp;
            bool stripPrivate = !cardIsPublic && (forOpponent || isHiddenField);

            if (!stripPrivate)
            {
                output.Write(buf, cardStart, cardEnd - cardStart);
                return;
            }

            // Pass 2: copy only non-private chunks
            int p = cardStart;
            while (p + 2 <= cardEnd)
            {
                ushort size = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(p, 2));
                if (size == 0)
                {
                    output.Write(buf, p, 2);
                    p += 2;
                    break;
                }

                int chunkEnd = p + 2 + size;
                var flag = (QueryFlags)BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(p + 2, 4));
                if (!IsPrivateQueryFlag(flag))
                    output.Write(buf, p, chunkEnd - p);

                p = chunkEnd;
                if (flag == QueryFlags.End)
                    break;
            }
        }

        private static bool IsPrivateQueryFlag(QueryFlags flag) => flag switch
        {
            QueryFlags.Code
            or QueryFlags.Alias
            or QueryFlags.Type
            or QueryFlags.Level
            or QueryFlags.Rank
            or QueryFlags.Attribute
            or QueryFlags.Race
            or QueryFlags.Attack
            or QueryFlags.Defense
            or QueryFlags.BaseAttack
            or QueryFlags.BaseDefense
            or QueryFlags.Status
            or QueryFlags.LScale
            or QueryFlags.RScale
            or QueryFlags.Link => true,
            _ => false
        };
    }
}