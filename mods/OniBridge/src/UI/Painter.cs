using System.Collections.Generic;
using UnityEngine;

namespace OniBridge.UI
{
    /// <summary>Kreslení obdélníků a ikon budov v IMGUI. Volat jen při události Repaint.</summary>
    internal static class Painter
    {
        /// <summary>Ikony budov; null = budova ikonu nemá.</summary>
        private static readonly Dictionary<BuildingDef, Sprite> Sprites = new Dictionary<BuildingDef, Sprite>();

        /// <summary>Vyplní obdélník barvou.</summary>
        public static void Fill(Rect rect, Color color)
        {
            var before = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = before;
        }

        /// <summary>Nakreslí rámeček dovnitř obdélníku.</summary>
        public static void Frame(Rect r, Color color, float width)
        {
            Fill(new Rect(r.x, r.y, r.width, width), color);
            Fill(new Rect(r.x, r.yMax - width, r.width, width), color);
            Fill(new Rect(r.x, r.y, width, r.height), color);
            Fill(new Rect(r.xMax - width, r.y, width, r.height), color);
        }

        /// <summary>Nakreslí poloprůhlednou ikonu budovy vepsanou do obdélníku (bez otočení).</summary>
        public static void Icon(Rect area, BuildingDef def, float alpha)
        {
            if (!Sprites.TryGetValue(def, out var sprite))
                Sprites[def] = sprite = def.GetUISprite();
            if (sprite == null)
                return;
            var r = sprite.textureRect;
            var tex = sprite.texture;
            float scale = Mathf.Min(area.width / r.width, area.height / r.height);
            var target = new Rect(0, 0, r.width * scale, r.height * scale) { center = area.center };
            var before = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(target, tex,
                new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height));
            GUI.color = before;
        }
    }
}
