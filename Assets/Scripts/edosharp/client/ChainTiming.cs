using Edosharp.Messages;

namespace Edosharp.Client
{
    public enum ChainTimingMode
    {
        Off,    // Auto-decline all optional non-trigger chains (EDOPro: Ignore Chain)
        Smart,  // Prompt on triggers, forced chains, or chains with SpeCount > 0 (EDOPro default)
        On,     // Prompt whenever at least 1 chainable card is available (EDOPro: Chain When Avail)
        Always  // Always prompt, even with 0 activatable cards (EDOPro: Always Chain — bluffing)
    }

    public static class ChainTiming
    {
        /// <summary>
        /// Evaluates a SelectChainPrompt under the given mode.
        /// Returns true with an automatic response (decline -1, or 0 if autoChainOrder on forced chains),
        /// or false when the player/UI should be prompted.
        /// </summary>
        public static bool TryGetAutoResponse(
            SelectChainPrompt prompt,
            ChainTimingMode mode,
            bool autoChainOrder,
            out byte[] response)
        {
            bool isTriggerWindow = prompt.SpeCount == 0x7F;
            int count = prompt.Chains.Count;

            if (!isTriggerWindow && !prompt.Forced)
            {
                bool shouldDecline = mode switch
                {
                    ChainTimingMode.Off => true,
                    ChainTimingMode.Smart => count == 0 || prompt.SpeCount == 0,
                    ChainTimingMode.On => count == 0,
                    ChainTimingMode.Always => false,
                    _ => false
                };

                if (shouldDecline)
                {
                    response = ResponseBuilder.DeclineChain();
                    return true;
                }
            }

            if (autoChainOrder && prompt.Forced && mode != ChainTimingMode.On && mode != ChainTimingMode.Always)
            {
                response = ResponseBuilder.Chain(0);
                return true;
            }

            response = null;
            return false;
        }
    }
}