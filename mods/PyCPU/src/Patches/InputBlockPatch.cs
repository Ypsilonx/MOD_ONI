using HarmonyLib;

namespace PyCPU
{
    /// <summary>
    /// Nepustí do hry klávesy psané v editoru ani klikání a kolečko nad jeho oknem. Tudy prochází každý stisk dřív,
    /// než ho hra rozešle (pauza, kamera, zkratky, nástroje). Volá se jen při stisku nebo uvolnění, ne každý snímek.
    /// </summary>
    [HarmonyPatch(typeof(KInputController), nameof(KInputController.QueueButtonEvent))]
    public static class KInputController_QueueButtonEvent_Patch
    {
        /// <summary>Zahodí stisk, který patří editoru.</summary>
        /// <param name="key_def">Klávesa nebo tlačítko myši.</param>
        /// <param name="is_down">True = stisk. Uvolnění projde vždy, aby hře nezůstala klávesa „držená“.</param>
        /// <returns>False = hra se o stisku nedozví.</returns>
        public static bool Prefix(KInputController.KeyDef key_def, bool is_down)
        {
            if (!is_down)
                return true;
            if (key_def.mKeyCode == KKeyCode.Escape)
                return !ScriptEditorWindow.BlocksEscape;
            return IsMouse(key_def.mKeyCode) ? !ScriptEditorWindow.BlocksMouse : !ScriptEditorWindow.BlocksKeyboard;
        }

        /// <summary>Tlačítko myši nebo kolečko.</summary>
        private static bool IsMouse(KKeyCode key) =>
            (key >= KKeyCode.Mouse0 && key <= KKeyCode.Mouse6)
            || key == KKeyCode.MouseScrollDown || key == KKeyCode.MouseScrollUp;
    }
}
