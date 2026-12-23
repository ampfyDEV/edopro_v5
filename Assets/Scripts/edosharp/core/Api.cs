using System;
using System.Runtime.InteropServices;
using Edosharp.Core.Structs;

namespace Edosharp.Core
{
    public static class Api
    {


        public const int ExpectedVersionMajor = 11;
        public const int ExpectedVersionMinor = 0;

        private const string Ocgcore = "ocgcore";
        private const CallingConvention Cdecl = CallingConvention.Cdecl;

        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern void OCG_GetVersion(out int major, out int minor);

        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern int OCG_CreateDuel(out IntPtr duel, in OCG_DuelOptions options);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern void OCG_DestroyDuel(IntPtr duel);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern void OCG_DuelNewCard(IntPtr duel, in OCG_NewCardInfo info);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern void OCG_StartDuel(IntPtr duel);

        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern int OCG_DuelProcess(IntPtr duel);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern IntPtr OCG_DuelGetMessage(IntPtr duel, out uint length);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern void OCG_DuelSetResponse(IntPtr duel, byte[] buffer, uint length);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern int OCG_LoadScript(IntPtr duel, byte[] buffer, uint length, string name);

        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern uint OCG_DuelQueryCount(IntPtr duel, byte team, uint loc);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern IntPtr OCG_DuelQuery(IntPtr duel, out uint length, in OCG_QueryInfo info);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern IntPtr OCG_DuelQueryLocation(IntPtr duel, out uint length, in OCG_QueryInfo info);
        [DllImport(Ocgcore, CallingConvention = Cdecl)]
        public static extern IntPtr OCG_DuelQueryField(IntPtr duel, out uint length);



        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void OCG_DataReader(IntPtr payload, uint code, ref OCG_CardData data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void OCG_DataReaderDone(IntPtr payload, ref OCG_CardData data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int OCG_ScriptReader(IntPtr payload, IntPtr duel, IntPtr name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void OCG_LogHandler(IntPtr payload, IntPtr str, int type);

    }
}