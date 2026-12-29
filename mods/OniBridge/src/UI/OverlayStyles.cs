using System;
using UnityEngine;

namespace OniBridge.UI
{
    /// <summary>Společný vzhled oken a popisků mostu. Vytvořit až uvnitř OnGUI, po použití uvolnit.</summary>
    internal sealed class OverlayStyles : IDisposable
    {
        // --- Nastavení k doladění podle sebe ---
        public const int FontSize = 14;
        private static readonly Color PanelColor = new Color(0.11f, 0.12f, 0.15f, 0.95f);
        // ---

        public readonly GUIStyle Window, Text, Tag;
        /// <summary>Plné tlačítko, barvu mu dá <c>GUI.backgroundColor</c> (běžné tlačítko je tmavé a barva se na něm ztratí).</summary>
        public readonly GUIStyle SolidButton;
        private readonly Texture2D background;

        public OverlayStyles()
        {
            background = new Texture2D(1, 1);
            background.SetPixel(0, 0, PanelColor);
            background.Apply();
            Window = new GUIStyle(GUI.skin.window) { fontSize = FontSize, fontStyle = FontStyle.Bold };
            Window.normal.background = Window.onNormal.background = background;
            Text = new GUIStyle(GUI.skin.label) { fontSize = FontSize, wordWrap = true, richText = true };
            Tag = new GUIStyle(GUI.skin.label) { fontSize = FontSize, wordWrap = false, padding = new RectOffset(4, 4, 1, 1) };
            SolidButton = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            foreach (var state in new[] { SolidButton.normal, SolidButton.hover, SolidButton.active, SolidButton.focused })
            {
                state.background = Texture2D.whiteTexture;
                state.textColor = Color.black;
            }
        }

        /// <summary>Uvolní texturu, je to nativní objekt a vrstva vzniká při každém načtení savu.</summary>
        public void Dispose() => UnityEngine.Object.Destroy(background);

        /// <summary>Popisek na tmavém podkladu, spodním okrajem k danému bodu. Volat jen při Repaint.</summary>
        public void DrawTag(Vector2 bottomLeft, string label, Color color)
        {
            var content = new GUIContent(label);
            var size = Tag.CalcSize(content);
            var rect = new Rect(bottomLeft.x, bottomLeft.y - size.y - 2f, size.x, size.y);
            Painter.Fill(rect, new Color(0f, 0f, 0f, 0.75f));
            Tag.normal.textColor = color;
            Tag.Draw(rect, content, false, false, false, false);
        }
    }
}
