using Edosharp.Data;

namespace Edosharp.Host
{
    public sealed class Duelist
    {
        public string Name { get; }
        public IDuelClient Client { get; }
        public Deck OriginalDeck { get; internal set; }
        public Deck Deck { get; set; }

        public Duelist(string name, IDuelClient client, Deck deck)
        {
            Name = name;
            Client = client;
            OriginalDeck = deck;
            Deck = deck;
        }
    }

    public sealed class DuelTeam
    {
        public int Id { get; }
        public Duelist[] Duelists { get; }
        public int ActiveIndex { get; private set; }

        public Duelist ActiveDuelist => Duelists[ActiveIndex];

        public DuelTeam(int id, Duelist[] duelists)
        {
            Id = id;
            Duelists = duelists;
        }

        public void SetActiveDuelist(int index) => ActiveIndex = index;
        public void AdvanceActiveDuelist() => ActiveIndex = (ActiveIndex + 1) % Duelists.Length;

        public void SendToTeam(byte[] msg)
        {
            foreach (var duelist in Duelists)
                duelist.Client?.OnMessage(msg);
        }
    }
}