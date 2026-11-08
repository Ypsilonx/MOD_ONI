using System.Linq;
using BuildAdvisor.Core;
using BuildAdvisor.Core.Model;
using BuildAdvisor.Colony;
using UnityEngine;

namespace BuildAdvisor.UI
{
    /// <summary>
    /// Okno rádce (IMGUI): vlevo seznam návodů, vpravo vyhodnocení vybraného návodu proti kolonii.
    /// Otevírá a zavírá se zkratkou. Snímek kolonie se počítá jen při otevření, výběru a tlačítkem
    /// „Obnovit“, ne každý snímek.
    /// </summary>
    public class AdvisorWindow : MonoBehaviour
    {
        // --- Nastavení k doladění podle sebe ---
        /// <summary>Klávesa zkratky (s Ctrl+Shift).</summary>
        private const KeyCode HotkeyKey = KeyCode.B;
        private const float WindowWidth = 900f;
        private const float WindowHeight = 640f;
        private const float ListWidth = 230f;
        private const int FontSize = 14;
        /// <summary>Barva pozadí okna; poslední složka = neprůhlednost (1 = plné, výchozí skin Unity je moc průhledný).</summary>
        private static readonly Color BackgroundColor = new Color(0.11f, 0.12f, 0.15f, 0.97f);
        // ---

        private const int WindowId = 0x0BA0;

        private bool visible;
        private Rect windowRect;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private int selected;
        private RecipeReport report;

        private GUIStyle text;
        private GUIStyle header;
        private GUIStyle mono;
        private GUIStyle window;

        /// <summary>Okno vycentruje na obrazovce.</summary>
        private void Awake()
        {
            windowRect = new Rect((Screen.width - WindowWidth) / 2, (Screen.height - WindowHeight) / 2, WindowWidth, WindowHeight);
        }

        /// <summary>Hlídá zkratku Ctrl+Shift+klávesa.</summary>
        private void Update()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (ctrl && shift && Input.GetKeyDown(HotkeyKey))
            {
                visible = !visible;
                if (visible)
                    Refresh();
            }
        }

        /// <summary>Přepočítá vyhodnocení vybraného návodu nad čerstvým snímkem kolonie.</summary>
        private void Refresh()
        {
            var recipes = RecipeStore.Recipes;
            if (recipes.Count == 0)
            {
                report = null;
                return;
            }
            selected = Mathf.Clamp(selected, 0, recipes.Count - 1);
            var snapshot = SnapshotBuilder.Build(RecipeStore.AllBuildingIds());
            report = RecipeEvaluator.Evaluate(recipes[selected], snapshot);
        }

        /// <summary>Vykreslí okno (Unity volá několikrát za snímek).</summary>
        private void OnGUI()
        {
            if (!visible)
                return;
            EnsureStyles();
            windowRect = GUILayout.Window(WindowId, windowRect, DrawWindow, "BuildAdvisor – rádce staveb", window);
        }

        /// <summary>Styly se smí vytvořit až uvnitř OnGUI (GUI.skin jinde neexistuje).</summary>
        private void EnsureStyles()
        {
            if (text != null)
                return;
            text = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = FontSize };
            header = new GUIStyle(text) { fontStyle = FontStyle.Bold, fontSize = FontSize + 4 };
            mono = new GUIStyle(text) { wordWrap = false, font = Font.CreateDynamicFontFromOSFont("Consolas", FontSize) };

            var background = new Texture2D(1, 1);
            background.SetPixel(0, 0, BackgroundColor);
            background.Apply();
            window = new GUIStyle(GUI.skin.window) { fontSize = FontSize + 2, fontStyle = FontStyle.Bold };
            window.normal.background = background;
            window.onNormal.background = background; // okno s fokusem
        }

        /// <summary>Obsah okna: seznam návodů a detail.</summary>
        private void DrawWindow(int id)
        {
            GUILayout.BeginHorizontal();
            DrawList();
            DrawDetail();
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        /// <summary>Levý sloupec: návody, obnovení, znovunačtení YAML, zavření.</summary>
        private void DrawList()
        {
            GUILayout.BeginVertical(GUILayout.Width(ListWidth));
            listScroll = GUILayout.BeginScrollView(listScroll);
            var recipes = RecipeStore.Recipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                string label = i == selected ? $"<b>▶ {recipes[i].Name}</b>" : recipes[i].Name;
                if (GUILayout.Button(label, new GUIStyle(GUI.skin.button) { richText = true, alignment = TextAnchor.MiddleLeft }))
                {
                    selected = i;
                    detailScroll = Vector2.zero;
                    Refresh();
                }
            }
            GUILayout.EndScrollView();

            // Okno se přepočítá jen při otevření a výběru návodu; tímhle po změnách v kolonii (nový výzkum, zásoby).
            if (GUILayout.Button("Přepočítat podle kolonie"))
                Refresh();
            if (GUILayout.Button("Načíst návody znovu"))
            {
                RecipeStore.Reload();
                Refresh();
            }
            if (GUILayout.Button("Zavřít (Ctrl+Shift+B)"))
                visible = false;
            GUILayout.EndVertical();
        }

        /// <summary>Pravý sloupec: chyby návodů a vyhodnocení vybraného návodu.</summary>
        private void DrawDetail()
        {
            detailScroll = GUILayout.BeginScrollView(detailScroll);

            foreach (var error in RecipeStore.Errors)
                GUILayout.Label($"<color=#ff8080>Chyba návodu: {error}</color>", text);

            if (report == null)
            {
                GUILayout.Label("Žádné návody (složka recipes\\ v modu).", text);
                GUILayout.EndScrollView();
                return;
            }

            var recipe = report.Recipe;
            GUILayout.Label(recipe.Name, header);
            Paragraph("Problém", recipe.Problem);
            Paragraph("Princip", recipe.Principle);

            string verdict = report.HighestSatisfiedLevel >= 0
                ? $"<color=#80ff80>Teď postavíš: úroveň {report.HighestSatisfiedLevel + 1} – {recipe.Levels[report.HighestSatisfiedLevel].Name}</color>"
                : "<color=#ffb060>Zatím nepostavíš žádnou úroveň – viz „Chybí“ u první úrovně.</color>";
            GUILayout.Label(verdict, text);

            for (int i = 0; i < report.Levels.Count; i++)
                DrawLevel(i, report.Levels[i]);

            if (recipe.Pitfalls.Count > 0)
                GUILayout.Label("<b>Pasti</b>\n" + string.Join("\n", recipe.Pitfalls.Select(p => "• " + p)), text);
            if (recipe.Sources.Count > 0)
                GUILayout.Label("<b>Zdroje</b>\n" + string.Join("\n", recipe.Sources), text);

            GUILayout.EndScrollView();
        }

        /// <summary>Jedna úroveň: budovy, materiály s tipy, co chybí, schéma.</summary>
        private void DrawLevel(int index, LevelReport level)
        {
            GUILayout.Space(10);
            string status = level.Satisfied ? "<color=#80ff80>lze postavit</color>" : "<color=#ff8080>chybí</color>";
            GUILayout.Label($"<b>Úroveň {index + 1}: {level.Level.Name}</b> ({status})", text);
            if (!string.IsNullOrEmpty(level.Level.Note))
                GUILayout.Label(level.Level.Note, text);

            foreach (var b in level.Buildings)
                GUILayout.Label($"• {b.Slot.Count}× {b.Name} – {BuildingStatusText(b.Status)}", text);

            foreach (var r in level.Roles)
            {
                string best = r.Best != null ? DescribeChoice(r.Best) : "<color=#ff8080>nic vhodného</color>";
                GUILayout.Label($"• <b>{r.Role.Name}</b>: {best}", text);
                if (r.BetterOption != null)
                    GUILayout.Label($"    tip: lepší je {DescribeChoice(r.BetterOption)}", text);
            }

            foreach (var m in level.Missing)
                GUILayout.Label($"<color=#ff8080>Chybí: {m}</color>", text);

            if (level.Level.Schema.Count > 0)
            {
                GUILayout.Label(string.Join("\n", level.Level.Schema), mono);
                GUILayout.Label(string.Join("   ", level.Level.Legend.Select(kv => $"{kv.Key} = {kv.Value}")), text);
            }
        }

        /// <summary>Odstavec „Nadpis: text“, prázdný text se vynechá.</summary>
        private void Paragraph(string title, string body)
        {
            if (!string.IsNullOrEmpty(body))
                GUILayout.Label($"<b>{title}:</b> {body}", text);
        }

        /// <summary>Materiál s klíčovými vlastnostmi a dostupností, např. „Keramika (k 0.62, ↑ 1850 °C; máš 3000 kg)“.</summary>
        private static string DescribeChoice(MaterialChoice c)
        {
            var e = c.Element;
            string temps = e.State == MaterialState.Solid
                ? $"tání {e.HighTempC:F0} °C"
                : $"{e.LowTempC:F0} až {e.HighTempC:F0} °C";
            return $"{e.Name} (vodivost {e.Conductivity:0.###}, měrné teplo {e.HeatCapacity:0.###}, {temps}; {AvailabilityText(c)})";
        }

        /// <summary>Dostupnost materiálu česky.</summary>
        private static string AvailabilityText(MaterialChoice c)
        {
            switch (c.Availability)
            {
                case Availability.Enough: return $"máš {c.Element.AvailableKg:F0} kg";
                case Availability.InWorld: return "objeveno ve světě";
                case Availability.NotEnough: return $"<color=#ffb060>jen {c.Element.AvailableKg:F0} kg</color>";
                default: return "<color=#ff8080>neobjeveno</color>";
            }
        }

        /// <summary>Stav budovy česky.</summary>
        private static string BuildingStatusText(BuildingStatus s)
        {
            switch (s)
            {
                case BuildingStatus.Available: return "<color=#80ff80>vyzkoumáno</color>";
                case BuildingStatus.NotResearched: return "<color=#ff8080>nevyzkoumáno</color>";
                default: return "<color=#ff8080>hra ji nezná</color>";
            }
        }
    }
}
