namespace Edosharp.Core.Enums
{
    public enum OCG_DuelStatus
    {
        OCG_DUEL_STATUS_END,        // 0 — nothing left to process, duel over
        OCG_DUEL_STATUS_AWAITING,   // 1 — needs OCG_DuelSetResponse before the next Process
        OCG_DUEL_STATUS_CONTINUE    // 2 — call Process again
    }
}