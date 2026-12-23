using System;

namespace Edosharp.Core.Enums
{
    [Flags]
    public enum CardFormat : uint
    {
        None = 0,
        Ocg = 0x1,
        Tcg = 0x2,
        Anime = 0x4,
        Illegal = 0x8,
        VideoGame = 0x10,
        Custom = 0x20,
        Speed = 0x40,
        Prerelease = 0x100,
        Rush = 0x200,
        Legend = 0x400,
        Hidden = 0x1000,

        OcgTcg = Ocg | Tcg,
        Official = Ocg | Tcg | Prerelease
    }
}