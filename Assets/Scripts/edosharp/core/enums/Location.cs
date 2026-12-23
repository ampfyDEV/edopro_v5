namespace Edosharp.Core.Enums
{
    [System.Flags]
    public enum CardLocation : uint
    {
        None = 0,
        Deck = 0x1,
        Hand = 0x2,
        MonsterZone = 0x4,
        SpellZone = 0x8,
        Grave = 0x10,
        Removed = 0x20,
        Extra = 0x40,
        Overlay = 0x80,
        Onfield = 0xC,
    }
}