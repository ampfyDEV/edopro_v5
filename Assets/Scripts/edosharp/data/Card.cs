
using System;
using System.Data;
using Edosharp.Core.Enums;
using Edosharp.Core.Structs;

namespace Edosharp.Data
{
    public class Card
    {
        public uint Id;
        public uint Alias;
        public ushort[] Setcodes;
        public uint Type;
        public uint Level;
        public uint Attribute;
        public ulong Race;
        public int Attack;
        public int Defense;
        public uint LScale;
        public uint RScale;
        public uint LinkMarker;

        public uint Ot;
        public uint Category;
        public ulong Setcode;
        public string Name;
        public string Desc;
        public string[] Str = new string[16];

        internal Card(IDataRecord reader)
        {
            Id = (uint)reader.GetInt64(0);
            Ot = (uint)reader.GetInt64(1);
            Alias = (uint)reader.GetInt64(2);
            Type = (uint)reader.GetInt64(4);
            Attack = reader.GetInt32(5);
            Defense = reader.GetInt32(6);

            int level = unchecked((int)reader.GetInt64(7));
            Level = level < 0 ? unchecked((uint)-(level & 0xff)) : (uint)(level & 0xff);
            LScale = (uint)((level >> 24) & 0xff);
            RScale = (uint)((level >> 16) & 0xff);

            Race = (ulong)reader.GetInt64(8);   // uint64 in the ABI, not int32
            Attribute = (uint)reader.GetInt64(9);
            Category = (uint)reader.GetInt64(10);

            if (HasType(CardType.Link))
            {
                LinkMarker = (uint)Defense;
                Defense = 0;
            }

            Setcode = (ulong)reader.GetInt64(3);

            var list = new ushort[4];
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                ushort sc = (ushort)((Setcode >> (i * 16)) & 0xFFFF);
                if (sc != 0) list[count++] = sc;
            }
            Setcodes = count == 0 ? Array.Empty<ushort>() : list[..count];

            Name = reader.GetString(12);
            Desc = reader.GetString(13);
            for (int i = 0; i < 16; i++)
                Str[i] = reader.GetString(14 + i);
        }


        public OCG_CardData ToCardData()
        {
            return new OCG_CardData()
            {
                code = Id,
                alias = Alias,
                type = Type,
                level = Level,
                attribute = Attribute,
                race = Race,
                attack = Attack,
                defense = Defense,
                lscale = LScale,
                rscale = RScale,
                link_marker = LinkMarker,
                setcodes = IntPtr.Zero
            };
        }

        public bool HasType(CardType type) => (Type & (uint)type) != 0;
    }
}