using System.Collections.Generic;
using BuildAdvisor.Core;
using BuildAdvisor.Core.Model;
using UnityEngine;

namespace BuildAdvisor.UI
{
    /// <summary>
    /// Vykreslí schéma úrovně: text v pevné mřížce znaků a přes znaky z <c>icons</c> ikony budov ze hry.
    /// Rozložení se počítá jednou na úroveň (<see cref="SchemaLayout"/>), ikony se drží v cache.
    /// </summary>
    internal static class SchemaView
    {
        /// <summary>Ikona budovy menší než tolik pixelů se zvětší (jednoznakové budovy jako „[P]“), aby byla vidět.</summary>
        private const float MinIconSize = 32f;

        /// <summary>Ikony budov podle ID; null = budova nemá ikonu nebo ji hra nezná.</summary>
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        /// <summary>Rozložení schématu úrovně; velikost budov bere ze hry.</summary>
        /// <param name="level">Úroveň návodu.</param>
        public static SchemaLayout Layout(RecipeLevel level) =>
            SchemaLayout.Build(level.Schema, level.Icons, id =>
            {
                var def = Assets.GetBuildingDef(id);
                return def != null ? (def.WidthInCells, def.HeightInCells, def.IsTilePiece) : ((int, int, bool)?)null;
            });

        /// <summary>Nakreslí schéma do layoutu okna.</summary>
        /// <param name="layout">Předpočítané rozložení.</param>
        /// <param name="mono">Neproporcionální styl textu (určuje velikost buňky).</param>
        /// <param name="iconBack">Podklad pod ikonou větší budovy.</param>
        public static void Draw(SchemaLayout layout, GUIStyle mono, Texture2D iconBack)
        {
            var content = new GUIContent(string.Join("\n", layout.Lines));
            var rect = GUILayoutUtility.GetRect(content, mono);
            GUI.Label(rect, content, mono);

            float cell = mono.CalcSize(new GUIContent("M")).x;
            float line = mono.lineHeight;
            float ox = rect.x + mono.padding.left;
            float oy = rect.y + mono.padding.top;

            foreach (var icon in layout.Icons)
            {
                var sprite = SpriteFor(icon.BuildingId);
                var area = new Rect(ox + icon.Col * cell, oy + icon.Row * line, icon.Width * cell, icon.Height * line);
                if (icon.IsTile)
                {
                    // Dlaždice přesně do buňky: rám zdí pak vypadá jako zeď, ne jako hromada ikon.
                    if (sprite != null)
                        DrawSprite(area, sprite);
                    continue;
                }
                GUI.DrawTexture(area, iconBack);
                if (sprite != null)
                    DrawSprite(Fit(area, sprite), sprite);
            }
        }

        /// <summary>
        /// Vysvětlivky schématu, každá na vlastním řádku. Znak s ikonou se ukáže jako stejná ikona jako ve schématu,
        /// ostatní znaky tučně.
        /// </summary>
        /// <param name="level">Úroveň návodu (legenda a ikony).</param>
        /// <param name="text">Styl textu vysvětlivky.</param>
        public static void DrawLegend(RecipeLevel level, GUIStyle text)
        {
            foreach (var kv in level.Legend)
            {
                GUILayout.BeginHorizontal();
                var sprite = level.Icons.TryGetValue(kv.Key, out var id) ? SpriteFor(id) : null;
                // Víceznakové klíče („SB“, „AND“) potřebují širší místo než ikona.
                float width = sprite != null ? MinIconSize : Mathf.Max(MinIconSize, text.CalcSize(new GUIContent($"<b>{kv.Key}</b>")).x);
                var slot = GUILayoutUtility.GetRect(width, MinIconSize, GUILayout.Width(width), GUILayout.Height(MinIconSize));
                if (sprite != null)
                    DrawSprite(Fit(slot, sprite), sprite);
                else
                    GUI.Label(slot, $"<b>{kv.Key}</b>", text);
                GUILayout.Label(kv.Value, text);
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>Ikona budovy z její animace („ui“), s cache.</summary>
        private static Sprite SpriteFor(string buildingId)
        {
            if (!Sprites.TryGetValue(buildingId, out var sprite))
            {
                sprite = Assets.GetBuildingDef(buildingId)?.GetUISprite();
                Sprites[buildingId] = sprite;
            }
            return sprite;
        }

        /// <summary>Obdélník pro ikonu: zachová poměr stran, malou plochu zvětší na <see cref="MinIconSize"/> kolem středu.</summary>
        private static Rect Fit(Rect area, Sprite sprite)
        {
            float aspect = sprite.rect.width / sprite.rect.height;
            float w = area.width, h = w / aspect;
            if (h > area.height)
            {
                h = area.height;
                w = h * aspect;
            }
            float scale = Mathf.Max(1f, MinIconSize / Mathf.Max(w, h));
            w *= scale;
            h *= scale;
            return new Rect(area.center.x - w / 2, area.center.y - h / 2, w, h);
        }

        /// <summary>Nakreslí sprite (výřez z atlasu textur) do obdélníku.</summary>
        private static void DrawSprite(Rect target, Sprite sprite)
        {
            var tex = sprite.texture;
            var r = sprite.textureRect;
            var uv = new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height);
            GUI.DrawTextureWithTexCoords(target, tex, uv);
        }
    }
}
