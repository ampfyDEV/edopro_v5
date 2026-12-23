using System;
using System.Buffers.Binary;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public static class DuelMessage
    {
        public const byte WinReasonSurrendered = 0x00;
        public const byte WinReasonTimedOut = 0x03;
        public const byte WinReasonConnectionLost = 0x04;
        public const byte WinReasonWrongResponse = 0x05;
        public const byte WinReasonInternalError = 0x06;

        public static byte[] Start(
            byte playerType, uint lp0, uint lp1,
            ushort deck0, ushort extra0, ushort deck1, ushort extra1)
        {
            var msg = new byte[18];
            msg[0] = (byte)GameMessage.Start;
            msg[1] = playerType;
            BinaryPrimitives.WriteUInt32LittleEndian(msg.AsSpan(2, 4), lp0);
            BinaryPrimitives.WriteUInt32LittleEndian(msg.AsSpan(6, 4), lp1);
            BinaryPrimitives.WriteUInt16LittleEndian(msg.AsSpan(10, 2), deck0);
            BinaryPrimitives.WriteUInt16LittleEndian(msg.AsSpan(12, 2), extra0);
            BinaryPrimitives.WriteUInt16LittleEndian(msg.AsSpan(14, 2), deck1);
            BinaryPrimitives.WriteUInt16LittleEndian(msg.AsSpan(16, 2), extra1);
            return msg;
        }

        public static byte[] UpdateCard(byte con, CardLocation loc, byte seq, byte[] queryData)
        {
            var msg = new byte[4 + queryData.Length];
            msg[0] = (byte)GameMessage.UpdateCard;
            msg[1] = con;
            msg[2] = (byte)loc;
            msg[3] = seq;
            Buffer.BlockCopy(queryData, 0, msg, 4, queryData.Length);
            return msg;
        }

        public static byte[] UpdateData(byte con, CardLocation loc, byte[] queryData)
        {
            var msg = new byte[3 + queryData.Length];
            msg[0] = (byte)GameMessage.UpdateData;
            msg[1] = con;
            msg[2] = (byte)loc;
            Buffer.BlockCopy(queryData, 0, msg, 3, queryData.Length);
            return msg;
        }

        public static byte[] Waiting() => new[] { (byte)GameMessage.Waiting };

        public static byte[] Win(byte winner, byte reason) =>
            new[] { (byte)GameMessage.Win, winner, reason };
    }
}