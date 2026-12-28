using UnityEngine;

namespace PyCPU
{
    /// <summary>
    /// Nakreslí obarvený kód přes textové pole editoru, které má vlastní text průhledný (kurzor a výběr kreslí pole).
    /// Vrstvy se počítají jen při změně textu.
    /// </summary>
    internal sealed class CodePainter
    {
        /// <summary>Barvy podle <see cref="CodeKind"/> (motiv Dark+ z VS Code); tady jdou změnit.</summary>
        private static readonly Color32[] Colors =
        {
            new Color32(0xD4, 0xD4, 0xD4, 255), // Plain: operátory, závorky
            new Color32(0xC5, 0x86, 0xC0, 255), // Control: if, for, return
            new Color32(0x56, 0x9C, 0xD6, 255), // Keyword: def, and, True
            new Color32(0xDC, 0xDC, 0xAA, 255), // Function
            new Color32(0x4E, 0xC9, 0xB0, 255), // Type
            new Color32(0x9C, 0xDC, 0xFE, 255), // Variable
            new Color32(0xCE, 0x91, 0x78, 255), // String
            new Color32(0xB5, 0xCE, 0xA8, 255), // Number
            new Color32(0x6A, 0x99, 0x55, 255), // Comment
        };

        private readonly GUIStyle[] styles = new GUIStyle[PythonHighlighter.KindCount];
        private readonly GUIContent[] layers = new GUIContent[PythonHighlighter.KindCount];
        private string source;

        /// <summary>Vytvoří styly vrstev odvozené od stylu textového pole, aby se text přesně kryl.</summary>
        public CodePainter(GUIStyle codeStyle)
        {
            for (int i = 0; i < styles.Length; i++)
            {
                styles[i] = new GUIStyle(codeStyle);
                styles[i].normal.textColor = Colors[i];
            }
        }

        /// <summary>Vykreslí kód; volat jen při události Repaint.</summary>
        /// <param name="area">Obdélník textového pole.</param>
        /// <param name="code">Text pole.</param>
        public void Draw(Rect area, string code)
        {
            if (code != source)
            {
                source = code;
                string[] parts = PythonHighlighter.Split(code);
                for (int i = 0; i < layers.Length; i++)
                    layers[i] = parts[i] == null ? null : new GUIContent(parts[i]);
            }
            for (int i = 0; i < layers.Length; i++)
                if (layers[i] != null)
                    styles[i].Draw(area, layers[i], false, false, false, false);
        }
    }
}
