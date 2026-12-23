using System;
using System.Collections.Generic;
using Edosharp.Host;
using Edosharp.Messages;

namespace Edosharp.Client
{
    public sealed class LocalDuelClient : IDuelClient
    {
        private readonly Queue<byte[]> _queue = new Queue<byte[]>();

        public DuelState State { get; } = new DuelState();
        public int PendingCount => _queue.Count;

        public event Action<DuelEvent> OnEvent;
        public event Action<DuelPrompt> OnPrompt;

        public void OnMessage(byte[] msg)
        {
            _queue.Enqueue(msg);
        }

        /// <summary>
        /// Processes a single queued message (ideal for Unity animation playback).
        /// Returns false when the queue is empty.
        /// </summary>
        public bool StepOne()
        {
            if (_queue.Count == 0)
                return false;

            byte[] raw = _queue.Dequeue();
            var type = CoreMessage.GetMessageType(raw);

            if (CoreMessage.RequiresAnswer(type))
            {
                var prompt = PromptParser.Parse(raw);
                State.SetPrompt(prompt);
                if (prompt != null)
                    OnPrompt?.Invoke(prompt);
            }
            else
            {
                var ev = EventParser.Parse(raw);
                State.Apply(ev);
                OnEvent?.Invoke(ev);
            }

            return true;
        }

        public void DrainAll()
        {
            while (StepOne()) { }
        }
    }
}