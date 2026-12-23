using System;
using System.Buffers.Binary;

namespace Edosharp.Messages
{
    public ref struct MsgReader
    {
        private readonly ReadOnlySpan<byte> _data;
        public int Position { get; private set; }
        public int Remaining => _data.Length - Position;

        public MsgReader(ReadOnlySpan<byte> data, int startOffset = 0)
        {
            _data = data;
            Position = startOffset;
        }

        public byte ReadByte() => _data[Position++];
        public bool ReadBool() => _data[Position++] != 0;

        public ushort ReadUInt16()
        {
            ushort v = BinaryPrimitives.ReadUInt16LittleEndian(_data.Slice(Position, 2));
            Position += 2;
            return v;
        }

        public short ReadInt16()
        {
            short v = BinaryPrimitives.ReadInt16LittleEndian(_data.Slice(Position, 2));
            Position += 2;
            return v;
        }

        public uint ReadUInt32()
        {
            uint v = BinaryPrimitives.ReadUInt32LittleEndian(_data.Slice(Position, 4));
            Position += 4;
            return v;
        }

        public int ReadInt32()
        {
            int v = BinaryPrimitives.ReadInt32LittleEndian(_data.Slice(Position, 4));
            Position += 4;
            return v;
        }

        public ulong ReadUInt64()
        {
            ulong v = BinaryPrimitives.ReadUInt64LittleEndian(_data.Slice(Position, 8));
            Position += 8;
            return v;
        }

        public LocInfo ReadLocInfo()
        {
            byte con = ReadByte();
            var loc = (Core.Enums.CardLocation)ReadByte();
            uint seq = ReadUInt32();
            var pos = (Core.Enums.CardPosition)ReadUInt32();
            return new LocInfo(con, loc, seq, pos);
        }

        public void Skip(int bytes) => Position += bytes;
    }
}