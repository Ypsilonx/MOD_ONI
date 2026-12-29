using OniBridge.Queries;
using OniBridge.UI;

namespace OniBridge.Actions
{
    /// <summary>Povolení zásahů do kolonie. Zapíná ho jen hráč tlačítkem ve hře, po načtení kolonie je vždy vypnuté.</summary>
    internal static class ActionGate
    {
        /// <summary>Vyhodí chybu, když kolonie není načtená nebo hráč zásahy nepovolil. Volat na začátku každého zásahu.</summary>
        public static void Require()
        {
            ColonyGuard.Require();
            if (PlanOverlay.Current == null || !PlanOverlay.Current.ActionsAllowed)
                throw new BridgeException("Zásahy nejsou povolené. Hráč je zapne ve hře tlačítkem „Claude: jen čte“ vpravo dole.");
        }

        /// <summary>Zapíše provedený zásah do Player.log.</summary>
        public static void Log(string what) => Debug.Log($"{OniBridgeMod.LogPrefix} Zásah: {what}");
    }
}
