using System.Runtime.InteropServices;

namespace Edosharp.Core.Structs
{
    [StructLayout(LayoutKind.Sequential)]
    public struct OCG_Player
    {
        public uint startingLP;
        public uint startingDrawCount;
        public uint drawCountPerTurn;


    }
}