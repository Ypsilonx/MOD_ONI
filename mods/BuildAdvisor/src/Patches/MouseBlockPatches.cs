using BuildAdvisor.UI;
using HarmonyLib;

namespace BuildAdvisor.Patches
{
    /// <summary>
    /// Okno rádce je IMGUI, takže ho hra nevidí jako své UI: klik a kolečko nad ním by jinak šly i do světa
    /// (kopání, stavba, zoom). Hra vstup rozesílá jako KButtonEvent; tady ho nad oknem spolkneme dřív,
    /// než ho zpracuje nástroj nebo kamera. IMGUI okno dostává myš zvlášť přes OnGUI, takže dál funguje.
    /// </summary>
    internal static class MouseBlock
    {
        /// <summary>Spolkne událost, když je myš nad oknem a jde o některou z akcí.</summary>
        /// <param name="e">Událost klávesy/myši od hry.</param>
        /// <param name="actions">Akce, které se nad oknem nemají dostat do hry.</param>
        /// <returns>true = událost spolknuta, původní metoda se nemá volat.</returns>
        public static bool Swallow(KButtonEvent e, params global::Action[] actions)
        {
            if (!AdvisorWindow.IsMouseOverWindow)
                return false;
            foreach (var action in actions)
                if (e.TryConsume(action))
                    return true;
            return false;
        }
    }

    /// <summary>Klik nad oknem nesmí spustit nástroj (kopání, stavba…) ani tažení výběru.</summary>
    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.OnKeyDown))]
    public static class PlayerControllerKeyDownPatch
    {
        /// <summary>Nad oknem spolkne stisk tlačítek myši.</summary>
        /// <param name="e">Událost od hry.</param>
        /// <returns>false = původní OnKeyDown se přeskočí.</returns>
        public static bool Prefix(KButtonEvent e) =>
            !MouseBlock.Swallow(e, global::Action.MouseLeft, global::Action.ShiftMouseLeft,
                global::Action.MouseRight, global::Action.MouseMiddle);
    }

    /// <summary>Kolečko nad oknem posouvá obsah okna, ne zoom kamery.</summary>
    [HarmonyPatch(typeof(CameraController), nameof(CameraController.OnKeyDown))]
    public static class CameraControllerKeyDownPatch
    {
        /// <summary>Nad oknem spolkne zoom kolečkem.</summary>
        /// <param name="e">Událost od hry.</param>
        /// <returns>false = původní OnKeyDown se přeskočí.</returns>
        public static bool Prefix(KButtonEvent e) =>
            !MouseBlock.Swallow(e, global::Action.ZoomIn, global::Action.ZoomOut);
    }
}
