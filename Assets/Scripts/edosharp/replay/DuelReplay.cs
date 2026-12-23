using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Edosharp.Core.Enums;
using Edosharp.Messages;

namespace Edosharp.Replay
{
    public sealed class ReplayDuelist
    {
        public string Name { get; }
        public List<uint> Main { get; }
        public List<uint> Extra { get; }

        public ReplayDuelist(string name, List<uint> main, List<uint> extra)
        {
            Name = name ?? string.Empty;
            Main = main ?? new List<uint>();
            Extra = extra ?? new List<uint>();
        }
    }

    public sealed class DuelReplay
    {
        public const uint MagicYrp1 = 0x31707279; // "yrp1"
        public const uint MagicYrpx = 0x58707279; // "yrpX"
        public const byte MsgOldReplayMode = 231;

        private const uint FlagCompressed = 0x1;
        private const uint FlagTag = 0x2;
        private const uint FlagLua64 = 0x10;
        private const uint FlagNewReplay = 0x20;
        private const uint Flag64BitDuelFlag = 0x100;
        private const uint FlagExtendedHeader = 0x200;
        private const uint DefaultFlags = FlagLua64 | FlagNewReplay | Flag64BitDuelFlag | FlagExtendedHeader;
        private const uint EncodedVersion = 40u | (1u << 8) | (11u << 16);
        private const int BaseHeaderSize = 32;
        private const int ExtendedHeaderSize = 72;

        private readonly SortedDictionary<byte, ReplayDuelist>[] _duelists =
        {
            new SortedDictionary<byte, ReplayDuelist>(),
            new SortedDictionary<byte, ReplayDuelist>()
        };

        public uint Timestamp { get; private set; }
        public ulong[] Seed { get; private set; } = new ulong[4];
        public uint StartingLP { get; private set; }
        public uint StartingDraw { get; private set; }
        public uint DrawPerTurn { get; private set; }
        public DuelFlag Flags { get; private set; }
        public List<uint> ExtraCards { get; private set; } = new();
        public List<byte[]> Messages { get; } = new();
        public List<byte[]> Responses { get; } = new();
        public int TurnCount { get; private set; }

        public IReadOnlyCollection<ReplayDuelist> Team0Duelists => _duelists[0].Values;
        public IReadOnlyCollection<ReplayDuelist> Team1Duelists => _duelists[1].Values;
        public bool HasYrp1Data => Team0Duelists.Count > 0 && Team1Duelists.Count > 0;

        public DuelReplay(
            uint timestamp,
            ulong[] seed4,
            uint startingLP,
            uint startingDraw,
            uint drawPerTurn,
            DuelFlag flags,
            List<uint> extraCards = null)
        {
            Timestamp = timestamp;
            Seed = seed4 != null && seed4.Length == 4 ? (ulong[])seed4.Clone() : new ulong[4];
            StartingLP = startingLP;
            StartingDraw = startingDraw;
            DrawPerTurn = drawPerTurn;
            Flags = flags;
            ExtraCards = extraCards != null ? new List<uint>(extraCards) : new List<uint>();
        }

        private DuelReplay() { }

        public void AddDuelist(byte coreTeam, byte duelistIndex, string name, List<uint> main, List<uint> extra)
        {
            if (coreTeam > 1) return;
            _duelists[coreTeam][duelistIndex] = new ReplayDuelist(
                name, new List<uint>(main), new List<uint>(extra));
        }

        public void RecordMessage(byte[] msg)
        {
            if (msg == null || msg.Length == 0) return;

            var type = CoreMessage.GetMessageType(msg);
            if (CoreMessage.RequiresAnswer(type))
                return;

            // Match Multirole: skip player-specific hints (Event=1, Message=2, SelectMsg=3, Desc=5)
            if (type == GameMessage.Hint && msg.Length >= 2)
            {
                byte hintType = msg[1];
                if (hintType is 1 or 2 or 3 or 5)
                    return;
            }

            if (type == GameMessage.NewTurn)
                TurnCount++;

            var copy = new byte[msg.Length];
            Buffer.BlockCopy(msg, 0, copy, 0, msg.Length);
            Messages.Add(copy);
        }

        public void RecordResponse(byte[] response)
        {
            if (response == null) return;
            var copy = new byte[response.Length];
            Buffer.BlockCopy(response, 0, copy, 0, response.Length);
            Responses.Add(copy);
        }

        public void PopLastResponse()
        {
            if (Responses.Count > 0)
                Responses.RemoveAt(Responses.Count - 1);
        }

        public void Save(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, ToYrpxBytes());
        }

        public static DuelReplay Load(string path) => FromBytes(File.ReadAllBytes(path));

        public byte[] ToYrpxBytes()
        {
            byte[] yrp1 = BuildYrp1Bytes();

            using var bodyMs = new MemoryStream();
            using (var bw = new BinaryWriter(bodyMs, Encoding.UTF8, leaveOpen: true))
            {
                WriteDuelistNames(bw);
                bw.Write((ulong)Flags);

                foreach (var msg in Messages)
                {
                    bw.Write(msg[0]);
                    bw.Write((uint)(msg.Length - 1));
                    if (msg.Length > 1)
                        bw.Write(msg, 1, msg.Length - 1);
                }

                // Append embedded YRP1 block as OLD_REPLAY_MODE (231), matching Multirole
                bw.Write(MsgOldReplayMode);
                bw.Write((uint)yrp1.Length);
                bw.Write(yrp1);
            }

            byte[] body = bodyMs.ToArray();
            var result = new byte[ExtendedHeaderSize + body.Length];
            WriteExtendedHeader(result.AsSpan(0, ExtendedHeaderSize), MagicYrpx, DefaultFlags, Timestamp, (uint)body.Length, null);
            Buffer.BlockCopy(body, 0, result, ExtendedHeaderSize, body.Length);
            return result;
        }

        private byte[] BuildYrp1Bytes()
        {
            using var bodyMs = new MemoryStream();
            using (var bw = new BinaryWriter(bodyMs, Encoding.UTF8, leaveOpen: true))
            {
                WriteDuelistNames(bw);
                bw.Write(StartingLP);
                bw.Write(StartingDraw);
                bw.Write(DrawPerTurn);
                bw.Write((ulong)Flags);

                for (int t = 0; t < 2; t++)
                {
                    foreach (var d in _duelists[t].Values)
                    {
                        WriteCodeList(bw, d.Main);
                        WriteCodeList(bw, d.Extra);
                    }
                }

                WriteCodeList(bw, ExtraCards);

                foreach (var r in Responses)
                {
                    if (r.Length > 255) continue;
                    bw.Write((byte)r.Length);
                    bw.Write(r);
                }
            }

            byte[] body = bodyMs.ToArray();
            var result = new byte[ExtendedHeaderSize + body.Length];
            WriteExtendedHeader(result.AsSpan(0, ExtendedHeaderSize), MagicYrp1, DefaultFlags, 0u, (uint)body.Length, Seed);
            Buffer.BlockCopy(body, 0, result, ExtendedHeaderSize, body.Length);
            return result;
        }

        public static DuelReplay FromBytes(byte[] data)
        {
            if (data == null || data.Length < BaseHeaderSize)
                throw new InvalidDataException("Replay buffer too small.");

            uint id = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0, 4));
            uint flags = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(8, 4));
            uint timestamp = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(12, 4));

            if (id != MagicYrpx && id != MagicYrp1)
                throw new InvalidDataException($"Unknown replay magic: 0x{id:X8}");
            if ((flags & FlagCompressed) != 0)
                throw new NotSupportedException("LZMA-compressed replays are not supported yet.");

            int headerLen = (flags & FlagExtendedHeader) != 0 ? ExtendedHeaderSize : BaseHeaderSize;
            if (data.Length < headerLen)
                throw new InvalidDataException("Truncated extended replay header.");

            var replay = new DuelReplay { Timestamp = timestamp };
            if (headerLen == ExtendedHeaderSize)
            {
                for (int i = 0; i < 4; i++)
                    replay.Seed[i] = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(40 + i * 8, 8));
            }

            using var ms = new MemoryStream(data, headerLen, data.Length - headerLen, writable: false);
            using var br = new BinaryReader(ms);

            var team0Names = ReadTeamNames(br, flags);
            var team1Names = ReadTeamNames(br, flags);

            if (id == MagicYrp1)
            {
                replay.ReadYrp1Body(br, flags, team0Names, team1Names);
            }
            else
            {
                replay.Flags = (flags & Flag64BitDuelFlag) != 0
                    ? (DuelFlag)br.ReadUInt64()
                    : (DuelFlag)br.ReadUInt32();

                for (byte i = 0; i < team0Names.Count; i++)
                    replay._duelists[0][i] = new ReplayDuelist(team0Names[i], new List<uint>(), new List<uint>());
                for (byte i = 0; i < team1Names.Count; i++)
                    replay._duelists[1][i] = new ReplayDuelist(team1Names[i], new List<uint>(), new List<uint>());

                while (ms.Position + 5 <= ms.Length)
                {
                    byte msgType = br.ReadByte();
                    uint len = br.ReadUInt32();
                    if (ms.Position + len > ms.Length)
                        break;

                    byte[] payload = br.ReadBytes((int)len);
                    if (msgType == MsgOldReplayMode)
                    {
                        var embedded = FromBytes(payload);
                        replay.MergeYrp1(embedded);
                        continue;
                    }

                    var full = new byte[1 + payload.Length];
                    full[0] = msgType;
                    if (payload.Length > 0)
                        Buffer.BlockCopy(payload, 0, full, 1, payload.Length);

                    if ((GameMessage)msgType == GameMessage.NewTurn)
                        replay.TurnCount++;
                    replay.Messages.Add(full);
                }
            }

            return replay;
        }

        private void ReadYrp1Body(BinaryReader br, uint headerFlags, List<string> t0Names, List<string> t1Names)
        {
            StartingLP = br.ReadUInt32();
            StartingDraw = br.ReadUInt32();
            DrawPerTurn = br.ReadUInt32();
            Flags = (headerFlags & Flag64BitDuelFlag) != 0
                ? (DuelFlag)br.ReadUInt64()
                : (DuelFlag)br.ReadUInt32();

            for (byte i = 0; i < t0Names.Count; i++)
                _duelists[0][i] = new ReplayDuelist(t0Names[i], ReadCodeList(br), ReadCodeList(br));
            for (byte i = 0; i < t1Names.Count; i++)
                _duelists[1][i] = new ReplayDuelist(t1Names[i], ReadCodeList(br), ReadCodeList(br));

            if ((headerFlags & FlagNewReplay) != 0)
                ExtraCards = ReadCodeList(br);

            while (br.BaseStream.Position < br.BaseStream.Length)
            {
                byte len = br.ReadByte();
                if (len == 0 || br.BaseStream.Position + len > br.BaseStream.Length)
                    break;
                Responses.Add(br.ReadBytes(len));
            }
        }

        private void MergeYrp1(DuelReplay yrp1)
        {
            Seed = (ulong[])yrp1.Seed.Clone();
            StartingLP = yrp1.StartingLP;
            StartingDraw = yrp1.StartingDraw;
            DrawPerTurn = yrp1.DrawPerTurn;
            ExtraCards = new List<uint>(yrp1.ExtraCards);

            _duelists[0].Clear();
            foreach (var kv in yrp1._duelists[0]) _duelists[0][kv.Key] = kv.Value;
            _duelists[1].Clear();
            foreach (var kv in yrp1._duelists[1]) _duelists[1][kv.Key] = kv.Value;

            Responses.Clear();
            Responses.AddRange(yrp1.Responses);
        }

        private void WriteDuelistNames(BinaryWriter bw)
        {
            for (int t = 0; t < 2; t++)
            {
                bw.Write((uint)_duelists[t].Count);
                foreach (var d in _duelists[t].Values)
                {
                    var nameBuf = new byte[40];
                    if (!string.IsNullOrEmpty(d.Name))
                    {
                        string trimmed = d.Name.Length > 19 ? d.Name.Substring(0, 19) : d.Name;
                        Encoding.Unicode.GetBytes(trimmed, 0, trimmed.Length, nameBuf, 0);
                    }
                    bw.Write(nameBuf);
                }
            }
        }

        private static List<string> ReadTeamNames(BinaryReader br, uint headerFlags)
        {
            uint count = (headerFlags & FlagNewReplay) != 0
                ? br.ReadUInt32()
                : ((headerFlags & FlagTag) != 0 ? 2u : 1u);

            var names = new List<string>((int)count);
            for (uint i = 0; i < count; i++)
            {
                byte[] buf = br.ReadBytes(40);
                string s = Encoding.Unicode.GetString(buf);
                int nul = s.IndexOf('\0');
                names.Add(nul >= 0 ? s.Substring(0, nul) : s);
            }
            return names;
        }

        private static void WriteCodeList(BinaryWriter bw, List<uint> codes)
        {
            bw.Write((uint)codes.Count);
            foreach (uint c in codes)
                bw.Write(c);
        }

        private static List<uint> ReadCodeList(BinaryReader br)
        {
            uint count = br.ReadUInt32();
            var list = new List<uint>((int)count);
            for (uint i = 0; i < count; i++)
                list.Add(br.ReadUInt32());
            return list;
        }

        private static void WriteExtendedHeader(
            Span<byte> dst, uint id, uint flags, uint timestamp, uint dataSize, ulong[] seed4)
        {
            dst.Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0, 4), id);
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(4, 4), EncodedVersion);
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(8, 4), flags);
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(12, 4), timestamp);
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(16, 4), dataSize);
            BinaryPrimitives.WriteUInt64LittleEndian(dst.Slice(32, 8), 1UL);
            if (seed4 != null && seed4.Length == 4)
            {
                for (int i = 0; i < 4; i++)
                    BinaryPrimitives.WriteUInt64LittleEndian(dst.Slice(40 + i * 8, 8), seed4[i]);
            }
        }
    }
}