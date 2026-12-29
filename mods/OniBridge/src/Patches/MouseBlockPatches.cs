using HarmonyLib;
using OniBridge.UI;

namespace OniBridge.Patches
{
    /// <summary>
    /// Panel plánu je IMGUI a hra ho nevidí: klik a kolečko nad ním by šly i do světa. Stejné řešení jako
    /// v BuildAdvisoru; mody jsou na sobě nezávislé, proto vlastní kopie.
    /// </summary>
    internal static class MouseBlock
    {
        /// <summary>Spolkne událost, když je myš nad panelem a jde o některou z akcí.</summary>
        /// <returns>true = původní metoda se nemá volat.</returns>
        public static bool Swallow(KButtonEvent e, params global::Action[] actions)
        {
            if (!PlanOverlay.IsMouseOverPanel && !ZoneOverlay.IsMouseOverPanel)
                return false;
            foreach (var action in actions)
                if (e.TryConsume(action))
                    return true;
            return false;
        }
    }

    /// <summary>Klik nad panelem nesmí spustit nástroj hry.</summary>
    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.OnKeyDown))]
    public static class PlayerControllerKeyDownPatch
    {
        public static bool Prefix(KButtonEvent e) =>
            !MouseBlock.Swallow(e, global::Action.MouseLeft, global::Action.ShiftMouseLeft,
                global::Action.MouseRight, global::Action.MouseMiddle);
    }

    /// <summary>Kolečko nad panelem nesmí měnit zoom.</summary>
    [HarmonyPatch(typeof(CameraController), nameof(CameraController.OnKeyDown))]
    public static class CameraControllerKeyDownPatch
    {
        public static bool Prefix(KButtonEvent e) =>
            !MouseBlock.Swallow(e, global::Action.ZoomIn, global::Action.ZoomOut);
    }
}
