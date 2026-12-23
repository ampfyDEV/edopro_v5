using System;
using System.Collections.Generic;
using Edosharp.Core.Enums;

namespace Edosharp.Messages
{
    public enum MsgDistType
    {
        SpecificTeamDuelistStripped,
        SpecificTeamDuelist,
        SpecificTeam,
        EveryoneExceptTeamDuelist,
        EveryoneStripped,
        Everyone
    }

    public static class CoreMessage
    {
        public static List<byte[]> Split(byte[] buffer)
        {
            var msgs = new List<byte[]>();
            if (buffer == null || buffer.Length == 0)
                return msgs;

            int pos = 0;
            while (pos < buffer.Length)
            {
                uint len = BitConverter.ToUInt32(buffer, pos);
                pos += sizeof(uint);

                var msg = new byte[len];
                Buffer.BlockCopy(buffer, pos, msg, 0, (int)len);
                msgs.Add(msg);
                pos += (int)len;
            }
            return msgs;
        }

        public static GameMessage GetMessageType(byte[] msg) => (GameMessage)msg[0];

        public static bool RequiresAnswer(GameMessage type) => type switch
        {
            GameMessage.SelectCard
            or GameMessage.SelectTribute
            or GameMessage.SelectUnselect
            or GameMessage.SelectBattleCmd
            or GameMessage.SelectIdleCmd
            or GameMessage.SelectEffectYn
            or GameMessage.SelectYesNo
            or GameMessage.SelectOption
            or GameMessage.SelectChain
            or GameMessage.SelectPlace
            or GameMessage.SelectDisfield
            or GameMessage.SelectPosition
            or GameMessage.SortCard
            or GameMessage.SortChain
            or GameMessage.SelectCounter
            or GameMessage.SelectSum
            or GameMessage.RockPaperScissors
            or GameMessage.AnnounceRace
            or GameMessage.AnnounceAttrib
            or GameMessage.AnnounceCard
            or GameMessage.AnnounceNumber => true,
            _ => false
        };

        public static MsgDistType GetDistributionType(byte[] msg)
        {
            switch (GetMessageType(msg))
            {
                case GameMessage.SelectCard:
                case GameMessage.SelectTribute:
                case GameMessage.SelectUnselect:
                    return MsgDistType.SpecificTeamDuelistStripped;

                case GameMessage.SelectBattleCmd:
                case GameMessage.SelectIdleCmd:
                case GameMessage.SelectEffectYn:
                case GameMessage.SelectYesNo:
                case GameMessage.SelectOption:
                case GameMessage.SelectChain:
                case GameMessage.SelectPlace:
                case GameMessage.SelectDisfield:
                case GameMessage.SelectPosition:
                case GameMessage.SortCard:
                case GameMessage.SortChain:
                case GameMessage.SelectCounter:
                case GameMessage.SelectSum:
                case GameMessage.RockPaperScissors:
                case GameMessage.AnnounceRace:
                case GameMessage.AnnounceAttrib:
                case GameMessage.AnnounceCard:
                case GameMessage.AnnounceNumber:
                case GameMessage.MissedEffect:
                    return MsgDistType.SpecificTeamDuelist;

                case GameMessage.Hint:
                    return (HintType)msg[1] switch
                    {
                        HintType.Event or HintType.Message or HintType.SelectMsg or HintType.Effect
                            => MsgDistType.SpecificTeamDuelist,
                        HintType.Skill
                            => MsgDistType.SpecificTeam,
                        HintType.OpSelected or HintType.Race or HintType.Attrib
                        or HintType.Code or HintType.Number or HintType.Zone
                            => MsgDistType.EveryoneExceptTeamDuelist,
                        _ => MsgDistType.Everyone
                    };

                case GameMessage.ConfirmCards:
                    // Layout: [0]=type, [1]=player, [2..5]=uint32 count, [6..9]=code, [10]=con, [11]=loc
                    if (BitConverter.ToUInt32(msg, 2) != 0 && (CardLocation)msg[11] == CardLocation.Deck)
                        return MsgDistType.SpecificTeamDuelist;
                    return MsgDistType.Everyone;

                case GameMessage.ShuffleHand:
                case GameMessage.ShuffleExtra:
                case GameMessage.Set:
                case GameMessage.Move:
                case GameMessage.SpSummoning:
                case GameMessage.Draw:
                case GameMessage.TagSwap:
                    return MsgDistType.EveryoneStripped;

                default:
                    return MsgDistType.Everyone;
            }
        }

        public static byte GetReceivingTeam(byte[] msg) =>
            GetMessageType(msg) == GameMessage.Hint ? msg[2] : msg[1];
    }
}