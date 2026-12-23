using System;
using System.Runtime.InteropServices;

namespace Edosharp.Core.Structs
{
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct OCG_DuelOptions
    {
        public fixed ulong seed[4];
        public ulong flags;
        public OCG_Player team1;
        public OCG_Player team2;
        public IntPtr cardReader;
        public IntPtr payload1;
        public IntPtr scriptReader;
        public IntPtr payload2;
        public IntPtr logHandler;
        public IntPtr payload3;
        public IntPtr cardReaderDone;
        public IntPtr payload4;
        public byte enableUnsafeLibraries;

        public void SetSeed(ulong s0, ulong s1, ulong s2, ulong s3)
        {
            seed[0] = s0; seed[1] = s1; seed[2] = s2; seed[3] = s3;
        }
    }

}