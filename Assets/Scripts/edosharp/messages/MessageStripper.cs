using System;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public readonly struct LocInfo
    {
        public const int Size = 10; // con(1) + loc(1) + seq(4) + pos(4)

        public readonly byte Con;
        public readonly CardLocation Loc;
        public readonly uint Seq;
        public readonly CardPosition Pos;

        public LocInfo(byte con, CardLocation loc, uint seq, CardPosition pos)
        {
            Con = con;
            Loc = loc;
            Seq = seq;
            Pos = pos;
        }

        public static LocInfo Read(byte[] buf, ref int pos)
        {
            byte con = buf[pos++];
            var loc = (CardLocation)buf[pos++];
            uint seq = BitConverter.ToUInt32(buf, pos); pos += 4;
            var cardPos = (CardPosition)BitConverter.ToUInt32(buf, pos); pos += 4;
            return new LocInfo(con, loc, seq, cardPos);
        }
    }

    public static class MessageStripper
    {
        /// <summary>
        /// Returns a copy of <paramref name="msg"/> with card codes hidden from <paramref name="team"/> zeroed out.
        /// For spectators, strip for both teams: StripForTeam(1, StripForTeam(0, msg)).
        /// </summary>
        public static byte[] StripForTeam(byte team, byte[] msg)
        {
            var copy = (byte[])msg.Clone();
            int pos = 1; // skip msg[0] (GameMessage type)

            switch (CoreMessage.GetMessageType(copy))
            {
                case GameMessage.Set:
                    // [1..4] code, [5..14] LocInfo
                    ZeroUInt32(copy, pos);
                    break;

                case GameMessage.ShuffleHand:
                case GameMessage.ShuffleExtra:
                    {
                        // [1] player, [2..5] count, [6..] count * uint32 code
                        if (copy[pos++] == team)
                            break;
                        uint count = ReadUInt32(copy, ref pos);
                        for (uint i = 0; i < count; i++)
                        {
                            ZeroUInt32(copy, pos);
                            pos += 4;
                        }
                        break;
                    }

                case GameMessage.Move:
                    {
                        // [1..4] code, [5..14] prev LocInfo, [15..24] curr LocInfo, [25..28] reason
                        int codeOffset = pos;
                        pos += 4 + LocInfo.Size; // skip code + previous location
                        var current = LocInfo.Read(copy, ref pos);
                        if (current.Con == team || IsLocInfoPublic(current))
                            break;
                        ZeroUInt32(copy, codeOffset);
                        break;
                    }

                case GameMessage.SpSummoning:
                    {
                        // [1..4] code, [5..14] curr LocInfo
                        int codeOffset = pos;
                        pos += 4;
                        var current = LocInfo.Read(copy, ref pos);
                        if (current.Con != team && (current.Pos & CardPosition.FaceDown) != 0)
                            ZeroUInt32(copy, codeOffset);
                        break;
                    }

                case GameMessage.Draw:
                    {
                        // [1] player, [2..5] count, [6..] count * (uint32 code, uint32 pos)
                        if (copy[pos++] == team)
                            break;
                        uint count = ReadUInt32(copy, ref pos);
                        ClearPositionArray(copy, count, ref pos);
                        break;
                    }

                case GameMessage.TagSwap:
                    {
                        // [1] player, [2..5] main, [6..9] extra, [10..13] extraP, [14..17] hand, [18..21] topDeck
                        if (copy[pos++] == team)
                            break;
                        pos += 4; // main deck count
                        uint count = ReadUInt32(copy, ref pos); // extra deck count
                        pos += 4; // face-up pendulum count
                        count += ReadUInt32(copy, ref pos); // hand count
                        pos += 4; // top-deck code
                        ClearPositionArray(copy, count, ref pos);
                        break;
                    }

                case GameMessage.SelectCard:
                    {
                        // [1] player, [2] cancelable, [3..6] min, [7..10] max, [11..14] count
                        pos += 1 + 1 + 4 + 4;
                        uint count = ReadUInt32(copy, ref pos);
                        ClearLocInfoArray(copy, count, team, ref pos);
                        break;
                    }

                case GameMessage.SelectTribute:
                    {
                        // [1] player, [2] cancelable, [3..6] min, [7..10] max, [11..14] count
                        // Entry: code(4) + con(1) + loc(1) + seq(4) + releaseParam(1)
                        pos += 1 + 1 + 4 + 4;
                        uint count = ReadUInt32(copy, ref pos);
                        for (uint i = 0; i < count; i++)
                        {
                            int codeOffset = pos;
                            pos += 4;
                            byte con = copy[pos++];
                            if (con != team)
                                ZeroUInt32(copy, codeOffset);
                            pos += 1 + 4 + 1; // loc + seq + releaseParam
                        }
                        break;
                    }

                case GameMessage.SelectUnselect:
                    {
                        // [1] player, [2] finishable, [3] cancelable, [4..7] min, [8..11] max
                        pos += 1 + 1 + 1 + 4 + 4;
                        uint count1 = ReadUInt32(copy, ref pos);
                        ClearLocInfoArray(copy, count1, team, ref pos);
                        uint count2 = ReadUInt32(copy, ref pos);
                        ClearLocInfoArray(copy, count2, team, ref pos);
                        break;
                    }
            }

            return copy;
        }

        private static bool IsLocInfoPublic(in LocInfo info)
        {
            if ((info.Loc & (CardLocation.Grave | CardLocation.Overlay)) != 0 &&
                (info.Loc & (CardLocation.Deck | CardLocation.Hand)) == 0)
                return true;

            return (info.Pos & CardPosition.FaceDown) == 0;
        }

        private static void ClearPositionArray(byte[] buf, uint count, ref int pos)
        {
            for (uint i = 0; i < count; i++)
            {
                int codeOffset = pos;
                pos += 4;
                var cardPos = (CardPosition)ReadUInt32(buf, ref pos);
                if ((cardPos & CardPosition.FaceUp) == 0)
                    ZeroUInt32(buf, codeOffset);
            }
        }

        private static void ClearLocInfoArray(byte[] buf, uint count, byte team, ref int pos)
        {
            for (uint i = 0; i < count; i++)
            {
                int codeOffset = pos;
                pos += 4;
                var info = LocInfo.Read(buf, ref pos);
                if (info.Con != team)
                    ZeroUInt32(buf, codeOffset);
            }
        }

        private static uint ReadUInt32(byte[] buf, ref int pos)
        {
            uint val = BitConverter.ToUInt32(buf, pos);
            pos += 4;
            return val;
        }

        private static void ZeroUInt32(byte[] buf, int offset)
        {
            buf[offset] = 0;
            buf[offset + 1] = 0;
            buf[offset + 2] = 0;
            buf[offset + 3] = 0;
        }
    }
}