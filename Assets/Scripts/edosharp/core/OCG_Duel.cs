using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using AOT;
using Edosharp.Core.Enums;
using Edosharp.Core.Structs;
using Edosharp.Data;
using UnityEngine;

namespace Edosharp.Core
{
    public class OCG_Duel : IDisposable
    {
        private IntPtr _duel;

        public ulong[] Seed { get; }

        public OCG_Duel(OCG_Player team1, OCG_Player team2, DuelFlag flag = DuelFlag.ModeMR5, ulong? seed = null)
            : this(team1, team2, flag, SplitMix64(seed ?? GenerateSeed()))
        {
        }

        public OCG_Duel(OCG_Player team1, OCG_Player team2, DuelFlag flag, ulong[] seed4)
        {
            if (seed4 == null || seed4.Length != 4)
                throw new ArgumentException("seed4 must have length 4.", nameof(seed4));

            CheckVersion();

            Seed = (ulong[])seed4.Clone();
            var opts = CreateDuelOptions(Seed, (ulong)flag, team1, team2);

            var status = (OCG_DuelCreationStatus)Api.OCG_CreateDuel(out _duel, in opts);
            if (status != OCG_DuelCreationStatus.OCG_DUEL_CREATION_SUCCESS || _duel == IntPtr.Zero)
                throw new InvalidOperationException($"OCG_CreateDuel failed: {status}");

            BootstrapScripts();
        }

        private static ulong GenerateSeed()
        {
            Span<byte> bytes = stackalloc byte[8];
            RandomNumberGenerator.Fill(bytes);
            return BitConverter.ToUInt64(bytes);
        }



        #region Callbacks

        private static readonly Api.OCG_ScriptReader ScriptReader = OnScriptReader;
        public static readonly IntPtr ScriptReaderPtr = Marshal.GetFunctionPointerForDelegate(ScriptReader);
        [MonoPInvokeCallback(typeof(Api.OCG_ScriptReader))]
        public static int OnScriptReader(IntPtr payload, IntPtr duel, IntPtr filePtr)
        {
            try
            {
                var file = Marshal.PtrToStringUTF8(filePtr);
                var data = ScriptProvider.GetScript(file, GamePaths.scriptPath);
                if (data == null)
                    return 0;

                return Api.OCG_LoadScript(duel, data, (uint)data.Length, file);
            }
            catch
            {
                return 0;
            }
        }


        private static readonly Api.OCG_DataReader DataReader = OnDataReader;
        public static readonly IntPtr DataReaderPtr = Marshal.GetFunctionPointerForDelegate(DataReader);
        [MonoPInvokeCallback(typeof(Api.OCG_DataReader))]
        private static void OnDataReader(IntPtr payload, uint code, ref OCG_CardData data)
        {
            try
            {
                if (!CardDatabase.TryGetCard(code, out Card card))
                {
                    data = default;
                    return;
                }

                data = card.ToCardData();

                if (card.Setcodes != null && card.Setcodes.Length > 0)
                {
                    int count = card.Setcodes.Length;
                    IntPtr ptr = Marshal.AllocHGlobal((count + 1) * sizeof(ushort));
                    for (int i = 0; i < count; i++)
                        Marshal.WriteInt16(ptr, i * sizeof(ushort), unchecked((short)card.Setcodes[i]));
                    Marshal.WriteInt16(ptr, count * sizeof(ushort), 0); // zero terminator
                    data.setcodes = ptr;
                }
            }
            catch
            {
                data = default;
            }
        }


        private static readonly Api.OCG_DataReaderDone DataReaderDone = OnDataReaderDone;

        public static readonly IntPtr DataReaderDonePtr = Marshal.GetFunctionPointerForDelegate(DataReaderDone);
        [MonoPInvokeCallback(typeof(Api.OCG_DataReaderDone))]
        private static void OnDataReaderDone(IntPtr payload, ref OCG_CardData data)
        {
            try
            {
                if (data.setcodes != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(data.setcodes);
                    data.setcodes = IntPtr.Zero;
                }
            }
            catch { }
        }


        private static readonly Api.OCG_LogHandler LogHandler = OnLogHandler;

        public static readonly IntPtr LogHandlerPtr = Marshal.GetFunctionPointerForDelegate(LogHandler);
        [MonoPInvokeCallback(typeof(Api.OCG_LogHandler))]
        private static void OnLogHandler(IntPtr payload, IntPtr str, int type)
        {
            try
            {
                string text = Marshal.PtrToStringUTF8(str) ?? string.Empty;
                switch ((OCG_LogTypes)type)
                {
                    case OCG_LogTypes.OCG_LOG_TYPE_ERROR:
                        Debug.LogError($"[ocgcore] {text}");
                        break;
                    case OCG_LogTypes.OCG_LOG_TYPE_FROM_SCRIPT:
                        Debug.LogWarning($"[script] {text}");
                        break;
                    default:
                        Debug.Log($"[ocgcore] {text}");
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        #endregion


        #region Duel Creations
        public static void CheckVersion()
        {
            Api.OCG_GetVersion(out int major, out int minor);
            if (major != Api.ExpectedVersionMajor)
                throw new InvalidOperationException(
                    $"ocgcore is v{major}.{minor}, expected v{Api.ExpectedVersionMajor}.x");
            if (minor < Api.ExpectedVersionMinor)
                Debug.LogWarning($"ocgcore is v{major}.{minor}, built against " +
                                 $"v{Api.ExpectedVersionMajor}.{Api.ExpectedVersionMinor}");
        }

        private static OCG_DuelOptions CreateDuelOptions(ulong[] s, ulong flags, OCG_Player team1, OCG_Player team2)
        {
            var opts = new OCG_DuelOptions();
            opts.SetSeed(s[0], s[1], s[2], s[3]);
            opts.flags = flags;
            opts.team1 = team1;
            opts.team2 = team2;
            opts.cardReader = DataReaderPtr;
            opts.scriptReader = ScriptReaderPtr;
            opts.logHandler = LogHandlerPtr;
            opts.cardReaderDone = DataReaderDonePtr;
            opts.enableUnsafeLibraries = 0;

            return opts;
        }

        private static ulong[] SplitMix64(ulong state)
        {
            var seeds = new ulong[4];
            for (int i = 0; i < seeds.Length; i++)
            {
                ulong z = unchecked(state += 0x9E3779B97F4A7C15UL);
                z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
                z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
                seeds[i] = z ^ (z >> 31);
            }
            return seeds;
        }

        private static readonly string[] InitScripts = { "constant.lua", "utility.lua" };

        private void BootstrapScripts()
        {
            foreach (var script in InitScripts)
            {
                var data = ScriptProvider.GetScript(script, GamePaths.scriptPath);
                if (data == null || Api.OCG_LoadScript(_duel, data, (uint)data.Length, script) == 0)
                {
                    Dispose();
                    throw new InvalidOperationException($"Failed to load bootstrap script: {script}");
                }
            }
        }

        #endregion

        #region Duel Operations

        public void Start() => Api.OCG_StartDuel(_duel);
        public OCG_DuelStatus Process() => (OCG_DuelStatus)Api.OCG_DuelProcess(_duel);
        public byte[] GetMessage()
        {
            IntPtr p = Api.OCG_DuelGetMessage(_duel, out uint length);
            return Copy(p, length);
        }
        public void SetResponse(byte[] response)
        {
            Api.OCG_DuelSetResponse(_duel, response, (uint)response.Length);
        }
        public void SetResponse(int value)
        {
            Api.OCG_DuelSetResponse(_duel, BitConverter.GetBytes(value), sizeof(int));
        }

        public void AddCard(in OCG_NewCardInfo info) => Api.OCG_DuelNewCard(_duel, in info);
        public uint QueryCount(byte team, CardLocation loc)
        {
            return Api.OCG_DuelQueryCount(_duel, team, (uint)loc);
        }
        public byte[] Query(in OCG_QueryInfo info)
        {
            IntPtr p = Api.OCG_DuelQuery(_duel, out uint length, in info);
            return Copy(p, length);
        }

        public byte[] QueryLocation(in OCG_QueryInfo info)
        {
            IntPtr p = Api.OCG_DuelQueryLocation(_duel, out uint length, in info);
            return Copy(p, length);
        }

        public byte[] QueryField()
        {
            IntPtr p = Api.OCG_DuelQueryField(_duel, out uint length);
            return Copy(p, length);
        }


        private static byte[] Copy(IntPtr ptr, uint length)
        {
            if (ptr == IntPtr.Zero || length == 0)
                return Array.Empty<byte>();
            var buf = new byte[length];
            Marshal.Copy(ptr, buf, 0, (int)length);
            return buf;
        }

        public void DestroyDuel() => Dispose();

        #endregion

        public void Dispose()
        {
            if (_duel != IntPtr.Zero)
            {
                Api.OCG_DestroyDuel(_duel);
                _duel = IntPtr.Zero;
            }
            GC.SuppressFinalize(this);
        }

        ~OCG_Duel() => Dispose();
    }

}
