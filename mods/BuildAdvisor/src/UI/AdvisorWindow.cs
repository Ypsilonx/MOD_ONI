using System.Collections.Generic;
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
        /// <summary>Výchozí velikost okna (pak se dá měnit tažením za pravý dolní roh).</summary>
        private const float WindowWidth = 900f;
        private const float WindowHeight = 640f;
        private const float MinWindowWidth = 500f;
        private const float MinWindowHeight = 300f;
        private const float ListWidth = 230f;
        private const int FontSize = 14;
        /// <summary>Velikost písma schématu; určuje velikost buňky mřížky a tím i ikon budov.</summary>
        private const int SchemaFontSize = 26;
        /// <summary>Podklad pod ikonou budovy ve schématu.</summary>
        private static readonly Color IconBackColor = new Color(0.20f, 0.23f, 0.29f, 1f);
        /// <summary>Barva pozadí okna; poslední složka = neprůhlednost (1 = plné, výchozí skin Unity je moc průhledný).</summary>
        private static readonly Color BackgroundColor = new Color(0.11f, 0.12f, 0.15f, 0.97f);
        // ---

        private const int WindowId = 0x0BA0;
        private const float ResizeHandleSize = 20f;
        private const float TitleBarHeight = 24f;

        private bool visible;
        private bool resizing;
        private Rect windowRect;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private int selected;
        private RecipeReport report;

        /// <summary>Rozbalené sekce vybraného návodu, klíč „sekce:index úrovně“ (např. „steps:0“).</summary>
        private readonly HashSet<string> expanded = new HashSet<string>();

        private GUIStyle text;
        private GUIStyle header;
        private GUIStyle mono;
        private GUIStyle window;
        private GUIStyle listButton;
        private Texture2D background;
        private Texture2D iconBack;
        private Font monoFont;

        /// <summary>Rozložení schémat vybraného návodu podle indexu úrovně; maže se při každém přepočtu.</summary>
        private readonly Dictionary<int, SchemaLayout> schemas = new Dictionary<int, SchemaLayout>();

        /// <summary>
        /// Akce z tlačítka (výběr návodu, přepočet, znovunačtení) odložená do Update. Kdyby se report měnil
        /// uprostřed OnGUI, druhý průchod (MouseUp) by kreslil jiný počet prvků než Layout a Unity hodí výjimku.
        /// </summary>
        private System.Action pending;

        /// <summary>Právě běžící okno (jedno na načtenou hru), pro patche vstupu.</summary>
        private static AdvisorWindow current;

        /// <summary>
        /// Je myš nad otevřeným oknem? Podle toho patche v <c>MouseBlockPatches</c> nepustí klik a kolečko do hry.
        /// Během tažení za úchyt platí vždy, i když myš z okna vyjede.
        /// </summary>
        public static bool IsMouseOverWindow
        {
            get
            {
                if (current == null || !current.visible)
                    return false;
                if (current.resizing)
                    return true;
                // Input má počátek vlevo dole, GUI vlevo nahoře.
                var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                return current.windowRect.Contains(mouse);
            }
        }

        /// <summary>Okno vycentruje na obrazovce.</summary>
        private void Awake()
        {
            current = this;
            windowRect = new Rect((Screen.width - WindowWidth) / 2, (Screen.height - WindowHeight) / 2, WindowWidth, WindowHeight);
        }

        /// <summary>Provede odloženou akci z tlačítka a hlídá zkratku Ctrl+Shift+klávesa.</summary>
        private void Update()
        {
            if (pending != null)
            {
                var action = pending;
                pending = null;
                action();
            }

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
            schemas.Clear();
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
            UpdateResize();
            // GUI.Window (ne GUILayout.Window): drží přesně zadanou velikost, GUILayout uvnitř funguje dál.
            windowRect = GUI.Window(WindowId, windowRect, DrawWindow, "BuildAdvisor – rádce staveb", window);
        }

        /// <summary>
        /// Během tažení za úchyt nastaví velikost podle myši. Čte Input místo GUI událostí, protože
        /// při rychlém tažení myš opustí okno a události MouseDrag pak do okna nechodí.
        /// </summary>
        private void UpdateResize()
        {
            if (!resizing)
                return;
            if (!Input.GetMouseButton(0))
            {
                resizing = false;
                return;
            }
            // Input má počátek vlevo dole, GUI vlevo nahoře.
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            windowRect.width = Mathf.Clamp(mouse.x - windowRect.x, MinWindowWidth, Screen.width);
            windowRect.height = Mathf.Clamp(mouse.y - windowRect.y, MinWindowHeight, Screen.height);
        }

        /// <summary>Styly se smí vytvořit až uvnitř OnGUI (GUI.skin jinde neexistuje).</summary>
        private void EnsureStyles()
        {
            if (text != null)
                return;
            text = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = FontSize };
            header = new GUIStyle(text) { fontStyle = FontStyle.Bold, fontSize = FontSize + 4 };
            monoFont = Font.CreateDynamicFontFromOSFont("Consolas", SchemaFontSize);
            // richText vypnutý: schéma obsahuje „<-“ a „<==“, které nejsou značky.
            mono = new GUIStyle(text) { wordWrap = false, richText = false, font = monoFont, fontSize = SchemaFontSize };
            listButton = new GUIStyle(GUI.skin.button) { richText = true, alignment = TextAnchor.MiddleLeft };

            background = new Texture2D(1, 1);
            background.SetPixel(0, 0, BackgroundColor);
            background.Apply();
            iconBack = new Texture2D(1, 1);
            iconBack.SetPixel(0, 0, IconBackColor);
            iconBack.Apply();
            window = new GUIStyle(GUI.skin.window) { fontSize = FontSize + 2, fontStyle = FontStyle.Bold };
            window.normal.background = background;
            window.onNormal.background = background; // okno s fokusem
        }

        /// <summary>
        /// Textura a font jsou nativní objekty Unity, se zničením GameObjectu nezmizí. Okno vzniká znovu
        /// při každém načtení savu, bez úklidu by se hromadily.
        /// </summary>
        private void OnDestroy()
        {
            if (current == this)
                current = null;
            if (background != null)
                Destroy(background);
            if (iconBack != null)
                Destroy(iconBack);
            if (monoFont != null)
                Destroy(monoFont);
        }

        /// <summary>Obsah okna: seznam návodů, detail, úchyt pro změnu velikosti; přesouvá se za titulek.</summary>
        private void DrawWindow(int id)
        {
            // Úchyt se testuje před obsahem: jinak klik sebere posuvník detailu, který pod úchytem končí.
            var handle = new Rect(windowRect.width - ResizeHandleSize, windowRect.height - ResizeHandleSize, ResizeHandleSize, ResizeHandleSize);
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && handle.Contains(ev.mousePosition))
            {
                resizing = true;
                ev.Use();
            }

            GUILayout.BeginHorizontal();
            DrawList();
            DrawDetail();
            GUILayout.EndHorizontal();

            GUI.Label(handle, "◢", text);

            // Jen titulek: tažení kdekoli by se pralo s posuvníky a úchytem.
            GUI.DragWindow(new Rect(0, 0, windowRect.width, TitleBarHeight));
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
                if (GUILayout.Button(label, listButton))
                {
                    int index = i;
                    pending = () =>
                    {
                        selected = index;
                        detailScroll = Vector2.zero;
                        expanded.Clear();
                        Refresh();
                    };
                }
            }
            GUILayout.EndScrollView();

            // Okno se přepočítá jen při otevření a výběru návodu; tímhle po změnách v kolonii (nový výzkum, zásoby).
            if (GUILayout.Button("Přepočítat podle kolonie"))
                pending = Refresh;
            if (GUILayout.Button("Načíst návody znovu"))
            {
                pending = () =>
                {
                    RecipeStore.Reload();
                    Refresh();
                };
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

            // Úrovně s budovou z jiného DLC nebo nezapnutého modu se nekreslí, jen se vypíšou na konci.
            // Čísla úrovní zůstávají původní, ať sedí odkazy v textech („viz úroveň 4“).
            var hidden = new List<string>();
            for (int i = 0; i < report.Levels.Count; i++)
            {
                var level = report.Levels[i];
                if (level.HasUnknownBuilding)
                {
                    var unknown = level.Buildings.Where(b => b.Status == BuildingStatus.Unknown).Select(b => b.Slot.BuildingId);
                    hidden.Add($"{i + 1}. {level.Level.Name} (neznámá budova: {string.Join(", ", unknown)})");
                    continue;
                }
                DrawLevel(i, level);
            }
            if (hidden.Count > 0)
            {
                GUILayout.Space(10);
                GUILayout.Label("<color=#a0a0a0><b>Skryté úrovně</b> (jiné DLC, nezapnutý mod nebo chyba v návodu):\n"
                    + string.Join("\n", hidden) + "</color>", text);
            }

            if (recipe.Pitfalls.Count > 0)
                GUILayout.Label("<b>Pasti</b>\n" + string.Join("\n", recipe.Pitfalls.Select(p => "• " + p)), text);
            if (recipe.Sources.Count > 0)
                GUILayout.Label("<b>Zdroje</b>\n" + string.Join("\n", recipe.Sources), text);

            GUILayout.EndScrollView();
        }

        /// <summary>Jedna úroveň: budovy, materiály s tipy, co chybí, schéma a rozbalovací postup stavby.</summary>
        private void DrawLevel(int index, LevelReport level)
        {
            GUILayout.Space(10);
            string status = level.Satisfied ? "<color=#80ff80>lze postavit</color>" : "<color=#ff8080>chybí</color>";
            GUILayout.Label($"<b>Úroveň {index + 1}: {level.Level.Name}</b> ({status})", text);
            if (!string.IsNullOrEmpty(level.Level.Note))
                GUILayout.Label(level.Level.Note, text);

            GUILayout.Label("<b>Budovy</b>", text);
            foreach (var b in level.Buildings)
            {
                GUILayout.Label($"• {b.Slot.Count}× <b>{b.Name}</b> – {BuildingStatusText(b.Status)}", text);
                var role = level.Roles.FirstOrDefault(r => r.Role.Id == b.Slot.RoleId);
                if (role != null)
                    DrawMaterial("    postav z", role);
            }

            // Materiály, které nejsou stavebním materiálem budovy (chladivo, náplň místnosti…).
            var other = level.Roles.Where(r => level.Buildings.All(b => b.Slot.RoleId != r.Role.Id)).ToList();
            if (other.Count > 0)
            {
                GUILayout.Label("<b>Další materiály</b>", text);
                foreach (var r in other)
                    DrawMaterial($"• {r.Role.Name}", r);
            }

            foreach (var m in level.Missing)
                GUILayout.Label($"<color=#ff8080>Chybí: {m}</color>", text);

            if (level.Level.Schema.Count > 0)
            {
                if (!schemas.TryGetValue(index, out var layout))
                    schemas[index] = layout = SchemaView.Layout(level.Level);
                SchemaView.Draw(layout, mono, iconBack);
                SchemaView.DrawLegend(level.Level, text);
            }

            if (level.Settings.Count > 0)
            {
                GUILayout.Label("<b>Nastavení budov</b>", text);
                foreach (var setting in level.Settings)
                    GUILayout.Label($"• {setting}", text);
            }

            DrawCollapsible($"steps:{index}", "Postup stavby", "kroků", level.Steps, numbered: true);
            DrawCollapsible($"trouble:{index}", "Když to nefunguje", "bodů", level.Troubleshooting, numbered: false);
        }

        /// <summary>Řádek „popisek: nejlepší materiál“ a případně tip na lepší.</summary>
        private void DrawMaterial(string label, RoleReport r)
        {
            string best = r.Best != null ? $"<b>{DescribeChoice(r.Best)}</b>" : "<color=#ff8080>nemáš vhodný materiál</color>";
            GUILayout.Label($"{label}: {best}", text);
            if (r.BetterOption != null)
                GUILayout.Label($"        tip: lepší je {DescribeChoice(r.BetterOption)}", text);
        }

        /// <summary>Rozbalovací seznam: tlačítko „▶ Nadpis (N jednotek)“ a po rozbalení položky.</summary>
        /// <param name="key">Klíč stavu rozbalení (sekce + úroveň).</param>
        /// <param name="title">Nadpis sekce.</param>
        /// <param name="unit">Jednotka počtu v tlačítku („kroků“).</param>
        /// <param name="items">Položky; prázdný seznam = sekce se nezobrazí.</param>
        /// <param name="numbered">Číslovat položky (postup), jinak odrážky.</param>
        private void DrawCollapsible(string key, string title, string unit, List<string> items, bool numbered)
        {
            if (items.Count == 0)
                return;
            bool isOpen = expanded.Contains(key);
            string label = isOpen ? $"▼ Skrýt: {title}" : $"▶ {title} ({items.Count} {unit})";
            // Rozbalení mění počet prvků, proto až v Update (viz pending).
            if (GUILayout.Button(label, GUILayout.ExpandWidth(false)))
                pending = () => { if (!expanded.Remove(key)) expanded.Add(key); };
            if (!isOpen)
                return;
            for (int i = 0; i < items.Count; i++)
                GUILayout.Label(numbered ? $"<b>{i + 1}.</b> {items[i]}" : $"• {items[i]}", text);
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
            string overheat = e.OverheatModC != 0 ? $", přehřátí {e.OverheatModC:+0;-0} °C" : "";
            return $"{e.Name} (vodivost {e.Conductivity:0.###}, měrné teplo {e.HeatCapacity:0.###}, {temps}{overheat}; {AvailabilityText(c)})";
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
