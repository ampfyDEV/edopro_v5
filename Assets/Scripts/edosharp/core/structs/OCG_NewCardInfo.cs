using System.Runtime.InteropServices;

namespace Edosharp.Core.Structs
{
    [StructLayout(LayoutKind.Sequential)]
    public struct OCG_NewCardInfo
    {
        public byte team; /* either 0 or 1 */
        public byte duelist; /* index of original owner */
        public uint code;
        public byte con;
        public uint loc;
        public uint seq;
        public uint pos;
    }
}