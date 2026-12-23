using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using Edosharp.Data;
using Edosharp.Host;
using WindBot.Game;
using YGOSharp.Network.Enums;
using Deck = Edosharp.Data.Deck;

namespace Edosharp.WindBot
{
    public sealed class WindBotClient : IDuelClient
    {
        private const uint ServerHandshake = 4043399681u;
        private const uint ProtocolVersion = 40u | (1u << 8) | (10u << 16);

        private readonly DuelConfig _config;
        private readonly GameClient _client;
        private readonly Queue<byte[]> _incomingGameMsgs = new();

        public Deck Deck { get; private set; }
        public bool HasPendingMessages => _incomingGameMsgs.Count > 0 || _client.Connection.Outgoing.Count > 0;

        public event Action<byte[]> OnResponse;
        public event Action OnSurrender;
        public event Action<string> OnChat;

        public WindBotClient(
            DuelConfig config,
            string deckName,
            string botName = "WindBot",
            string opponentName = "Player",
            byte seat = 1,
            int bestOf = 1,
            string deckFile = null,
            string dialog = "default",
            int fixedHand = 0,
            bool debug = false,
            bool chat = false,
            int team0Count = 1,
            int team1Count = 1)
        {
            if (!WindBotHost.IsInitialized)
                throw new InvalidOperationException("Call WindBotHost.Initialize(...) before creating a WindBotClient.");

            _config = config ?? new DuelConfig();
            _client = new GameClient(botName, deckName, deckFile, dialog, fixedHand, debug, chat);
            _client.OnChat = msg => OnChat?.Invoke(msg);

            // Run lobby handshake synchronously in-memory so Deck is immediately ready
            string seat0 = seat == 0 ? botName : opponentName;
            string seat1 = seat == 0 ? opponentName : botName;
            FeedStoc(StocMessage.JoinGame, BuildJoinGame(_config, bestOf, team0Count, team1Count));
            FeedStoc(StocMessage.HsPlayerEnter, BuildPlayerEnter(seat0, 0));
            FeedStoc(StocMessage.HsPlayerEnter, BuildPlayerEnter(seat1, 1));
            FeedStoc(StocMessage.TypeChange, new[] { (byte)(seat & 0x0F) });

            while (_client.Connection.Outgoing.Count > 0)
            {
                var (id, payload) = _client.Connection.Outgoing.Dequeue();
                if (id == CtosMessage.UpdateDeck)
                    Deck = ParseUpdateDeck(payload, _config);
            }
        }

        // IDuelClient: enqueue only — never re-enter DuelProcessor.Process() synchronously
        public void OnMessage(byte[] msg)
        {
            if (msg == null || msg.Length == 0) return;
            _incomingGameMsgs.Enqueue(msg);
        }

        public RpsChoice PickRps()
        {
            FeedStoc(StocMessage.SelectHand);
            while (_client.Connection.Outgoing.Count > 0)
            {
                var (id, payload) = _client.Connection.Outgoing.Dequeue();
                if (id == CtosMessage.HandResult && payload.Length >= 1)
                    return (RpsChoice)payload[0];
            }
            return RpsChoice.Rock;
        }

        public bool PickTurnOrder()
        {
            FeedStoc(StocMessage.SelectTp);
            while (_client.Connection.Outgoing.Count > 0)
            {
                var (id, payload) = _client.Connection.Outgoing.Dequeue();
                if (id == CtosMessage.TpResult && payload.Length >= 1)
                    return payload[0] != 0;
            }
            return true;
        }

        public Deck GetSidedeck()
        {
            FeedStoc(StocMessage.ChangeSide);
            while (_client.Connection.Outgoing.Count > 0)
            {
                var (id, payload) = _client.Connection.Outgoing.Dequeue();
                if (id == CtosMessage.UpdateDeck)
                    Deck = ParseUpdateDeck(payload, _config);
            }
            return Deck;
        }

        /// <summary>
        /// Processes queued GameMsgs until the bot emits one Response/Surrender (or the queue empties).
        /// Returns true if an action was dispatched.
        /// </summary>
        public bool Pump()
        {
            if (DispatchNextOutgoing())
                return true;

            while (_incomingGameMsgs.Count > 0)
            {
                byte[] msg = _incomingGameMsgs.Dequeue();
                FeedStoc(StocMessage.GameMsg, msg);

                if (DispatchNextOutgoing())
                    return true;
            }

            return false;
        }

        private bool DispatchNextOutgoing()
        {
            while (_client.Connection.Outgoing.Count > 0)
            {
                var (id, payload) = _client.Connection.Outgoing.Dequeue();
                if (id == CtosMessage.Surrender)
                {
                    OnSurrender?.Invoke();
                    return true;
                }
                if (id == CtosMessage.Response)
                {
                    OnResponse?.Invoke(payload);
                    return true;
                }
            }
            return false;
        }

        private void FeedStoc(StocMessage id, byte[] body = null)
        {
            int bodyLen = body?.Length ?? 0;
            var packet = new byte[1 + bodyLen];
            packet[0] = (byte)id;
            if (bodyLen > 0)
                Buffer.BlockCopy(body, 0, packet, 1, bodyLen);
            _client.FeedPacket(packet);
        }

        private static byte[] BuildJoinGame(DuelConfig config, int bestOf, int team0Count = 1, int team1Count = 1)
        {
            var buf = new byte[56];
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), config.Banlist?.Hash ?? 0u);
            buf[4] = (byte)config.AllowedCards;
            buf[5] = 0;
            buf[6] = 5;
            buf[7] = (byte)(config.DontCheckDeckContent ? 1 : 0);
            buf[8] = (byte)(config.DontShuffle ? 1 : 0);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(12, 4), config.StartingLP);
            buf[16] = (byte)config.StartingDraw;
            buf[17] = (byte)config.DrawPerTurn;
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(18, 2), 0);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(20, 4), (uint)((ulong)config.Flags >> 32));
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(24, 4), ServerHandshake);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(28, 4), ProtocolVersion);
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(32, 4), team0Count);
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(36, 4), team1Count);
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(40, 4), bestOf);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(44, 4), (uint)config.Flags);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(48, 4), (uint)config.ForbiddenTypes);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(52, 4), (uint)config.ExtraRules);
            return buf;
        }

        private static byte[] BuildPlayerEnter(string name, byte seat)
        {
            var buf = new byte[41];
            if (!string.IsNullOrEmpty(name))
            {
                string trimmed = name.Length > 19 ? name.Substring(0, 19) : name;
                Encoding.Unicode.GetBytes(trimmed, 0, trimmed.Length, buf, 0);
            }
            buf[40] = seat;
            return buf;
        }

        private static Deck ParseUpdateDeck(byte[] payload, DuelConfig config)
        {
            if (payload == null || payload.Length < 8)
                return null;

            int mainExtraCount = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(0, 4));
            int sideCount = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(4, 4));
            if (mainExtraCount < 0 || sideCount < 0 || payload.Length < 8 + (mainExtraCount + sideCount) * 4)
                return null;

            var mainExtra = new List<uint>(mainExtraCount);
            var side = new List<uint>(sideCount);

            int offset = 8;
            for (int i = 0; i < mainExtraCount; i++, offset += 4)
                mainExtra.Add(BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(offset, 4)));
            for (int i = 0; i < sideCount; i++, offset += 4)
                side.Add(BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(offset, 4)));

            var raw = new Deck(mainExtra, null, side);
            return DeckValidator.Normalize(raw, config.Flags, out _);
        }
    }
}