using System;
using System.Collections.Generic;
using System.IO;
using YGOSharp.Network;
using YGOSharp.Network.Enums;

namespace WindBot
{
    public static class Program
    {
        public static string AssetPath = string.Empty;
        internal static Random Rand = new Random();
    }

    public static class Logger
    {
        public static Action<string> OnLog;
        public static Action<string> OnError;

        public static void WriteLine(string message) => OnLog?.Invoke(message);
        public static void DebugWriteLine(string message) => OnLog?.Invoke(message);
        public static void WriteErrorLine(string message) => OnError?.Invoke(message);
    }
}

namespace YGOSharp.Network
{
    public sealed class YGOClient
    {
        public Queue<(CtosMessage id, byte[] payload)> Outgoing { get; } = new();
        public bool IsClosed { get; private set; }

        public void Send(byte[] packet)
        {
            if (packet == null || packet.Length == 0) return;
            var id = (CtosMessage)packet[0];
            byte[] payload = packet.Length > 1 ? new byte[packet.Length - 1] : Array.Empty<byte>();
            if (packet.Length > 1)
                Buffer.BlockCopy(packet, 1, payload, 0, packet.Length - 1);
            Outgoing.Enqueue((id, payload));
        }

        public void Send(BinaryWriter writer) =>
            Send(((MemoryStream)writer.BaseStream).ToArray());

        public void Send(CtosMessage message) =>
            Outgoing.Enqueue((message, Array.Empty<byte>()));

        public void Send(CtosMessage message, byte value) =>
            Outgoing.Enqueue((message, new[] { value }));

        public void Send(CtosMessage message, int value) =>
            Outgoing.Enqueue((message, BitConverter.GetBytes(value)));

        public void Send(CtosMessage message, long value) =>
            Outgoing.Enqueue((message, BitConverter.GetBytes(value)));

        public void Close() => IsClosed = true;
    }
}

namespace WindBot.Game
{
    public sealed class GameClient
    {
        public YGOClient Connection { get; } = new();
        public GameBehavior Behavior { get; }

        public string Username;
        public string Deck;
        public string DeckFile;
        public string Dialog;
        public int Hand;
        public bool Debug;
        public bool _chat;

        public Action<string> OnChat;

        public GameClient(
            string username,
            string deck,
            string deckFile = null,
            string dialog = "default",
            int hand = 0,
            bool debug = false,
            bool chat = false)
        {
            Username = username;
            Deck = deck;
            DeckFile = deckFile;
            Dialog = dialog;
            Hand = hand;
            Debug = debug;
            _chat = chat;
            Behavior = new GameBehavior(this);
        }

        public void FeedPacket(byte[] stocPacket)
        {
            using var ms = new MemoryStream(stocPacket, false);
            using var reader = new BinaryReader(ms);
            Behavior.OnPacket(reader);
        }

        public void Chat(string message, bool forced)
        {
            if (forced || _chat)
                OnChat?.Invoke(message);
        }

        public void Surrender() => Connection.Send(CtosMessage.Surrender);

        public void Log(string message, int type)
        {
            if (type == 2) Logger.WriteErrorLine(message);
            else Logger.WriteLine(message);
        }
    }
}