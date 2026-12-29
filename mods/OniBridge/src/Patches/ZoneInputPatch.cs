using HarmonyLib;
using OniBridge.UI;

namespace OniBridge.Patches
{
    /// <summary>
    /// V režimu oblastí nepustí do hry kliky, Esc a klávesy psané do jména. Tudy prochází každý stisk dřív, než ho hra
    /// rozešle. Uvolnění projde vždy, aby hře nezůstala klávesa „držená“. Stejné řešení jako editor v PyCPU.
    /// </summary>
    [HarmonyPatch(typeof(KInputController), nameof(KInputController.QueueButtonEvent))]
    public static class ZoneInputPatch
    {
        /// <param name="key_def">Klávesa nebo tlačítko myši.</param>
        /// <param name="is_down">true = stisk.</param>
        /// <returns>false = hra se o stisku nedozví.</returns>
        public static bool Prefix(KInputController.KeyDef key_def, bool is_down)
        {
            if (!is_down)
                return true;
            var key = key_def.mKeyCode;
            if (key == KKeyCode.Escape)
                return !ZoneOverlay.BlocksEscape;
            if (key == KKeyCode.Mouse0 || key == KKeyCode.Mouse1)
                return !ZoneOverlay.BlocksClicks;
            // Prostřední tlačítko a kolečko zůstávají hře: posun a zoom mapy při vyznačování.
            bool mouse = (key >= KKeyCode.Mouse2 && key <= KKeyCode.Mouse6)
                || key == KKeyCode.MouseScrollDown || key == KKeyCode.MouseScrollUp;
            return mouse || !ZoneOverlay.BlocksKeyboard;
        }
    }
}
