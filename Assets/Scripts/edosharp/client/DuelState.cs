using System;
using System.Collections.Generic;
using Edosharp.Core.Enums;
using Edosharp.Messages;

namespace Edosharp.Client
{
    public sealed class ClientCard
    {
        public uint Code;
        public uint Alias;
        public CardType Type;
        public uint Level;
        public uint Rank;
        public uint Attribute;
        public ulong Race;
        public int Attack;
        public int Defense;
        public int BaseAttack;
        public int BaseDefense;
        public uint LScale;
        public uint RScale;
        public uint Link;
        public uint LinkMarker;
        public uint Status;

        public byte Controller;
        public byte Owner;
        public CardLocation Location;
        public uint Sequence;
        public CardPosition Position;
        public bool IsPublic;
        public bool IsHidden;

        public readonly List<ClientCard> Overlays = new List<ClientCard>();
        public readonly Dictionary<ushort, ushort> Counters = new Dictionary<ushort, ushort>();

        public void ApplyQuery(CardQueryData q)
        {
            if (q == null) return;
            var f = q.Flags;

            if ((f & QueryFlags.Code) != 0) Code = q.Code;
            else if (q.IsHidden || (Position & CardPosition.FaceDown) != 0) Code = 0;

            if ((f & QueryFlags.Position) != 0) Position = q.Position;
            if ((f & QueryFlags.Alias) != 0) Alias = q.Alias;
            if ((f & QueryFlags.Type) != 0) Type = q.Type;
            if ((f & QueryFlags.Level) != 0) Level = q.Level;
            if ((f & QueryFlags.Rank) != 0) Rank = q.Rank;
            if ((f & QueryFlags.Attribute) != 0) Attribute = q.Attribute;
            if ((f & QueryFlags.Race) != 0) Race = q.Race;
            if ((f & QueryFlags.Attack) != 0) Attack = q.Attack;
            if ((f & QueryFlags.Defense) != 0) Defense = q.Defense;
            if ((f & QueryFlags.BaseAttack) != 0) BaseAttack = q.BaseAttack;
            if ((f & QueryFlags.BaseDefense) != 0) BaseDefense = q.BaseDefense;
            if ((f & QueryFlags.Owner) != 0) Owner = q.Owner;
            if ((f & QueryFlags.Status) != 0) Status = q.Status;
            if ((f & QueryFlags.IsPublic) != 0) IsPublic = q.IsPublic;
            if ((f & QueryFlags.LScale) != 0) LScale = q.LScale;
            if ((f & QueryFlags.RScale) != 0) RScale = q.RScale;
            if ((f & QueryFlags.Link) != 0) { Link = q.Link; LinkMarker = q.LinkMarker; }
            if ((f & QueryFlags.IsHidden) != 0) IsHidden = q.IsHidden;

            if ((f & QueryFlags.Counters) != 0 && q.Counters != null)
            {
                Counters.Clear();
                foreach (uint packed in q.Counters)
                {
                    ushort type = (ushort)(packed & 0xFFFF);
                    ushort count = (ushort)(packed >> 16);
                    if (count > 0) Counters[type] = count;
                }
            }

            if ((f & QueryFlags.OverlayCard) != 0 && q.Overlays != null)
            {
                while (Overlays.Count < q.Overlays.Count)
                    Overlays.Add(new ClientCard { Controller = Controller, Location = Location | CardLocation.Overlay });
                while (Overlays.Count > q.Overlays.Count)
                    Overlays.RemoveAt(Overlays.Count - 1);
                for (int i = 0; i < q.Overlays.Count; i++)
                    Overlays[i].Code = q.Overlays[i];
            }
        }
    }

    public sealed class PlayerField
    {
        public int Lp;
        public readonly List<ClientCard> Deck = new List<ClientCard>();
        public readonly List<ClientCard> Extra = new List<ClientCard>();
        public readonly List<ClientCard> Hand = new List<ClientCard>();
        public readonly ClientCard[] MZone = new ClientCard[7]; // 0-4 MMZ, 5-6 EMZ
        public readonly ClientCard[] SZone = new ClientCard[8]; // 0-4 STZ, 5 Field, 6-7 PZone
        public readonly List<ClientCard> Grave = new List<ClientCard>();
        public readonly List<ClientCard> Removed = new List<ClientCard>();

        public void Reset(int lp, int deckCount, int extraCount, byte player)
        {
            Lp = lp;
            Deck.Clear(); Extra.Clear(); Hand.Clear(); Grave.Clear(); Removed.Clear();
            Array.Clear(MZone, 0, MZone.Length);
            Array.Clear(SZone, 0, SZone.Length);

            for (uint i = 0; i < deckCount; i++)
                Deck.Add(new ClientCard { Controller = player, Owner = player, Location = CardLocation.Deck, Sequence = i, Position = CardPosition.FaceDownDefence });
            for (uint i = 0; i < extraCount; i++)
                Extra.Add(new ClientCard { Controller = player, Owner = player, Location = CardLocation.Extra, Sequence = i, Position = CardPosition.FaceDownDefence });
        }
    }

    public sealed class DuelState
    {
        public byte LocalPlayerType { get; private set; }
        public readonly PlayerField[] Players = { new PlayerField(), new PlayerField() };
        public uint Turn { get; private set; }
        public byte TurnPlayer { get; private set; }
        public DuelPhase Phase { get; private set; }
        public readonly List<ChainingEvent> ChainStack = new List<ChainingEvent>();
        public DuelPrompt PendingPrompt { get; private set; }
        public bool IsFinished { get; private set; }
        public byte Winner { get; private set; }
        public byte WinReason { get; private set; }

        public void SetPrompt(DuelPrompt prompt) => PendingPrompt = prompt;
        public void ClearPrompt() => PendingPrompt = null;

        public void Apply(DuelEvent ev)
        {
            switch (ev)
            {
                case StartEvent s:
                    LocalPlayerType = s.PlayerType;
                    Turn = 0;
                    Phase = DuelPhase.None;
                    ChainStack.Clear();
                    PendingPrompt = null;
                    IsFinished = false;
                    Players[0].Reset((int)s.Lp0, s.Deck0, s.Extra0, 0);
                    Players[1].Reset((int)s.Lp1, s.Deck1, s.Extra1, 1);
                    break;

                case NewTurnEvent nt:
                    Turn++;
                    TurnPlayer = nt.Player;
                    break;

                case NewPhaseEvent np:
                    Phase = np.Phase;
                    break;

                case DrawEvent d:
                    ApplyDraw(d);
                    break;

                case MoveEvent m:
                    ApplyMove(m);
                    break;

                case PosChangeEvent pc:
                    {
                        var card = GetCard(pc.Con, pc.Loc, pc.Seq);
                        if (card != null)
                        {
                            card.Position = pc.CurrPos;
                            if (pc.Code != 0) card.Code = pc.Code;
                        }
                        break;
                    }

                case SetEvent set:
                    {
                        var card = GetCard(set.Loc.Con, set.Loc.Loc, set.Loc.Seq);
                        if (card != null)
                            card.Position = set.Loc.Pos;
                        break;
                    }

                case SwapEvent sw:
                    ApplySwap(sw);
                    break;

                case ShuffleCardsEvent sh:
                    {
                        var pile = sh.Type == GameMessage.ShuffleHand
                            ? Players[sh.Player].Hand
                            : Players[sh.Player].Extra;
                        for (int i = 0; i < Math.Min(pile.Count, sh.Codes.Count); i++)
                            pile[i].Code = sh.Codes[i];
                        break;
                    }

                case SwapGraveDeckEvent sg:
                    {
                        var p = Players[sg.Player];
                        var temp = new List<ClientCard>(p.Grave);
                        p.Grave.Clear();
                        p.Grave.AddRange(p.Deck);
                        p.Deck.Clear();
                        p.Deck.AddRange(temp);
                        Reindex(p.Grave, sg.Player, CardLocation.Grave);
                        Reindex(p.Deck, sg.Player, CardLocation.Deck);
                        break;
                    }

                case RemoveCardsEvent rm:
                    foreach (var loc in rm.Cards)
                        RemoveCard(loc);
                    break;

                case UpdateCardEvent uc:
                    {
                        var card = GetCard(uc.Con, uc.Loc, uc.Seq);
                        card?.ApplyQuery(uc.Card);
                        break;
                    }

                case UpdateDataEvent ud:
                    ApplyUpdateData(ud);
                    break;

                case LpEvent lp:
                    switch (lp.Type)
                    {
                        case GameMessage.Damage:
                        case GameMessage.PayLpCost:
                            Players[lp.Player].Lp = Math.Max(0, Players[lp.Player].Lp - (int)lp.Amount);
                            break;
                        case GameMessage.Recover:
                            Players[lp.Player].Lp += (int)lp.Amount;
                            break;
                        case GameMessage.LpUpdate:
                            Players[lp.Player].Lp = (int)lp.Amount;
                            break;
                    }
                    break;

                case ChainingEvent ch:
                    ChainStack.Add(ch);
                    break;

                case SimpleEvent se when se.Type == GameMessage.ChainEnd:
                    ChainStack.Clear();
                    break;

                case CounterEvent ct:
                    {
                        var card = GetCard(ct.Con, ct.Loc, ct.Seq);
                        if (card == null) break;
                        card.Counters.TryGetValue(ct.CounterType, out ushort cur);
                        if (ct.Type == GameMessage.AddCounter)
                            card.Counters[ct.CounterType] = (ushort)(cur + ct.Count);
                        else
                        {
                            int next = cur - ct.Count;
                            if (next <= 0) card.Counters.Remove(ct.CounterType);
                            else card.Counters[ct.CounterType] = (ushort)next;
                        }
                        break;
                    }

                case ShuffleSetCardEvent ssc:
                    ApplyShuffleSetCard(ssc);
                    break;

                case TagSwapEvent ts:
                    ApplyTagSwap(ts);
                    break;

                case WinEvent w:
                    IsFinished = true;
                    Winner = w.Winner;
                    WinReason = w.Reason;
                    PendingPrompt = null;
                    break;
            }
        }

        public ClientCard GetCard(byte con, CardLocation loc, uint seq)
        {
            if (con > 1) return null;
            var p = Players[con];
            if (loc == CardLocation.MonsterZone) return seq < p.MZone.Length ? p.MZone[seq] : null;
            if (loc == CardLocation.SpellZone) return seq < p.SZone.Length ? p.SZone[seq] : null;
            var list = GetPile(con, loc);
            return list != null && seq < list.Count ? list[(int)seq] : null;
        }

        private List<ClientCard> GetPile(byte con, CardLocation loc) => loc switch
        {
            CardLocation.Deck => Players[con].Deck,
            CardLocation.Extra => Players[con].Extra,
            CardLocation.Hand => Players[con].Hand,
            CardLocation.Grave => Players[con].Grave,
            CardLocation.Removed => Players[con].Removed,
            _ => null
        };

        private void ApplyDraw(DrawEvent d)
        {
            var p = Players[d.Player];
            foreach (var drawn in d.Cards)
            {
                ClientCard card;
                if (p.Deck.Count > 0)
                {
                    card = p.Deck[p.Deck.Count - 1];
                    p.Deck.RemoveAt(p.Deck.Count - 1);
                }
                else
                {
                    card = new ClientCard { Owner = d.Player };
                }

                card.Code = drawn.Code;
                card.Controller = d.Player;
                card.Location = CardLocation.Hand;
                card.Sequence = (uint)p.Hand.Count;
                card.Position = drawn.Position;
                p.Hand.Add(card);
            }
        }

        private void ApplyMove(MoveEvent m)
        {
            ClientCard card = m.Previous.Loc == CardLocation.None
                ? new ClientCard { Owner = m.Current.Con }
                : RemoveCard(m.Previous) ?? new ClientCard { Owner = m.Current.Con };

            if (m.Current.Loc == CardLocation.None)
                return; // token removed or card deleted

            if (m.Code != 0) card.Code = m.Code;
            else if ((m.Current.Pos & CardPosition.FaceDown) != 0 && m.Current.Con != LocalPlayerType)
                card.Code = 0;

            InsertCard(card, m.Current);
        }

        private void ApplySwap(SwapEvent sw)
        {
            var c1 = RemoveCard(sw.Loc1);
            var c2 = RemoveCard(sw.Loc2);
            if (c1 != null)
            {
                if (sw.Code1 != 0) c1.Code = sw.Code1;
                InsertCard(c1, sw.Loc2);
            }
            if (c2 != null)
            {
                if (sw.Code2 != 0) c2.Code = sw.Code2;
                InsertCard(c2, sw.Loc1);
            }
        }

        private void ApplyUpdateData(UpdateDataEvent ud)
        {
            if (ud.Con > 1) return;
            var p = Players[ud.Con];

            if (ud.Loc == CardLocation.MonsterZone)
            {
                for (int i = 0; i < Math.Min(p.MZone.Length, ud.Cards.Count); i++)
                    p.MZone[i]?.ApplyQuery(ud.Cards[i]);
                return;
            }
            if (ud.Loc == CardLocation.SpellZone)
            {
                for (int i = 0; i < Math.Min(p.SZone.Length, ud.Cards.Count); i++)
                    p.SZone[i]?.ApplyQuery(ud.Cards[i]);
                return;
            }

            var pile = GetPile(ud.Con, ud.Loc);
            if (pile == null) return;
            for (int i = 0; i < Math.Min(pile.Count, ud.Cards.Count); i++)
                pile[i]?.ApplyQuery(ud.Cards[i]);
        }

        private ClientCard RemoveCard(LocInfo info)
        {
            if (info.Con > 1) return null;

            if ((info.Loc & CardLocation.Overlay) != 0)
            {
                var hostLoc = info.Loc & ~CardLocation.Overlay;
                var host = GetCard(info.Con, hostLoc, info.Seq);
                int olSeq = (int)info.Pos;
                if (host != null && olSeq >= 0 && olSeq < host.Overlays.Count)
                {
                    var card = host.Overlays[olSeq];
                    host.Overlays.RemoveAt(olSeq);
                    return card;
                }
                return null;
            }

            var p = Players[info.Con];
            if (info.Loc == CardLocation.MonsterZone && info.Seq < p.MZone.Length)
            {
                var card = p.MZone[info.Seq];
                p.MZone[info.Seq] = null;
                return card;
            }
            if (info.Loc == CardLocation.SpellZone && info.Seq < p.SZone.Length)
            {
                var card = p.SZone[info.Seq];
                p.SZone[info.Seq] = null;
                return card;
            }

            var pile = GetPile(info.Con, info.Loc);
            if (pile != null && info.Seq < pile.Count)
            {
                var card = pile[(int)info.Seq];
                pile.RemoveAt((int)info.Seq);
                Reindex(pile, info.Con, info.Loc);
                return card;
            }
            return null;
        }

        private void InsertCard(ClientCard card, LocInfo info)
        {
            if (info.Con > 1) return;

            if ((info.Loc & CardLocation.Overlay) != 0)
            {
                var hostLoc = info.Loc & ~CardLocation.Overlay;
                var host = GetCard(info.Con, hostLoc, info.Seq);
                card.Controller = info.Con;
                card.Location = info.Loc;
                card.Position = info.Pos;
                host?.Overlays.Add(card);
                return;
            }

            card.Controller = info.Con;
            card.Location = info.Loc;
            card.Sequence = info.Seq;
            card.Position = info.Pos;

            var p = Players[info.Con];
            if (info.Loc == CardLocation.MonsterZone && info.Seq < p.MZone.Length)
            {
                p.MZone[info.Seq] = card;
                return;
            }
            if (info.Loc == CardLocation.SpellZone && info.Seq < p.SZone.Length)
            {
                p.SZone[info.Seq] = card;
                return;
            }

            var pile = GetPile(info.Con, info.Loc);
            if (pile != null)
            {
                int idx = Math.Min((int)info.Seq, pile.Count);
                pile.Insert(idx, card);
                Reindex(pile, info.Con, info.Loc);
            }
        }


        private static void Reindex(List<ClientCard> pile, byte con, CardLocation loc)
        {
            for (int i = 0; i < pile.Count; i++)
            {
                pile[i].Controller = con;
                pile[i].Location = loc;
                pile[i].Sequence = (uint)i;
            }
        }

        private void ApplyShuffleSetCard(ShuffleSetCardEvent ssc)
        {
            var moved = new List<ClientCard>(ssc.From.Count);
            foreach (var from in ssc.From)
            {
                var card = RemoveCard(from);
                if (card != null) card.Code = 0; // refreshed by post-query UpdateData for owner
                moved.Add(card);
            }

            for (int i = 0; i < moved.Count; i++)
            {
                if (moved[i] == null) continue;
                var dest = (i < ssc.To.Count && ssc.To[i].Loc != CardLocation.None) ? ssc.To[i] : ssc.From[i];
                InsertCard(moved[i], dest);
            }
        }

        private void ApplyTagSwap(TagSwapEvent ts)
        {
            var p = Players[ts.Player];
            p.Deck.Clear();
            for (uint i = 0; i < ts.MainDeckCount; i++)
                p.Deck.Add(new ClientCard { Controller = ts.Player, Owner = ts.Player, Location = CardLocation.Deck, Sequence = i, Position = CardPosition.FaceDownDefence });
            if (ts.TopDeckCode != 0 && p.Deck.Count > 0)
                p.Deck[p.Deck.Count - 1].Code = ts.TopDeckCode;

            p.Hand.Clear();
            for (int i = 0; i < ts.Hand.Count; i++)
                p.Hand.Add(new ClientCard { Code = ts.Hand[i].Code, Controller = ts.Player, Owner = ts.Player, Location = CardLocation.Hand, Sequence = (uint)i, Position = ts.Hand[i].Position });

            p.Extra.Clear();
            for (int i = 0; i < ts.Extra.Count; i++)
                p.Extra.Add(new ClientCard { Code = ts.Extra[i].Code, Controller = ts.Player, Owner = ts.Player, Location = CardLocation.Extra, Sequence = (uint)i, Position = ts.Extra[i].Position });
        }
    }
}