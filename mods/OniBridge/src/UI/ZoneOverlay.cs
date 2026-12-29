using System;
using System.Collections.Generic;
using System.Linq;
using OniBridge.Plans;
using OniBridge.Queries;
using UnityEngine;

namespace OniBridge.UI
{
    /// <summary>
    /// Režim oblastí: hráč tažením vyznačí obdélník a pojmenuje ho („koupelna“), Claude se ho pak při plánování drží.
    /// Mimo režim nejsou oblasti vidět.
    /// </summary>
    internal sealed class ZoneOverlay : MonoBehaviour
    {
        // --- Nastavení k doladění podle sebe ---
        private const float PanelWidth = 300f;
        private const float PanelX = 400f;
        private const float PanelY = 160f;
        private const int MaxNameLength = 40;
        private static readonly Color ZoneColor = new Color(0.75f, 0.55f, 1f);
        private static readonly Color DraftColor = new Color(1f, 0.95f, 0.40f);
        // ---

        private const int WindowId = 0x0B1E;
        private const string NameField = "OniBridgeZoneName";

        private List<Zone> zones = new List<Zone>();
        private bool loaded;
        private bool active;
        /// <summary>Políčko, kde tažení začalo; null = netáhne se.</summary>
        private Vector2Int? dragStart;
        /// <summary>Vyznačená oblast, která čeká na jméno.</summary>
        private Zone draft;
        private bool focusName;
        private Rect panel = new Rect(PanelX, PanelY, PanelWidth, 0f);
        /// <summary>Akce odložená do Update: uprostřed OnGUI se nesmí změnit počet prvků.</summary>
        private System.Action pending;
        private OverlayStyles styles;

        /// <summary>Vrstva v načtené kolonii, null v menu.</summary>
        public static ZoneOverlay Current { get; private set; }

        /// <summary>Oblasti kolonie na všech asteroidech.</summary>
        public IReadOnlyList<Zone> Zones
        {
            get
            {
                if (!loaded)
                    zones = ZoneStore.Load();
                loaded = true;
                return zones;
            }
        }

        private static bool IsOn => Current != null && Current.active && !PlanOverlay.IsMenuOpen;

        /// <summary>Levé a pravé tlačítko v režimu oblastí nepatří hře.</summary>
        public static bool BlocksClicks => IsOn;

        /// <summary>Při psaní jména nesmí klávesy ovládat hru.</summary>
        public static bool BlocksKeyboard => IsOn && Current.draft != null;

        /// <summary>Esc v režimu oblastí režim zavře, menu hry se neotevře.</summary>
        public static bool BlocksEscape => IsOn;

        /// <summary>Je myš nad panelem oblastí?</summary>
        public static bool IsMouseOverPanel => IsOn && Current.panel.Contains(Painter.MousePosition());

        private void Awake() => Current = this;

        private void OnDestroy()
        {
            styles?.Dispose();
            if (Current == this)
                Current = null;
        }

        /// <summary>Zapne nebo vypne režim; rozdělané vyznačení zahodí.</summary>
        public void Toggle()
        {
            active = !active;
            dragStart = null;
            draft = null;
            panel.height = 0f;
        }

        /// <summary>Odložené akce a tažení myší.</summary>
        private void Update()
        {
            var action = pending;
            pending = null;
            action?.Invoke();
            if (!IsOn)
            {
                dragStart = null;
                return;
            }
            if (draft != null)
                return;
            if (dragStart == null)
            {
                if (Input.GetMouseButtonDown(0) && !IsMouseOverPanel && !PlanOverlay.IsMouseOverPanel)
                    dragStart = MouseCell();
                return;
            }
            if (Input.GetMouseButtonDown(1))
            {
                dragStart = null;
                return;
            }
            if (!Input.GetMouseButtonUp(0))
                return;
            draft = Between(dragStart.Value, MouseCell());
            dragStart = null;
            focusName = true;
            panel.height = 0f;
        }

        /// <summary>Obdélník mezi dvěma políčky oříznutý na aktivní asteroid, null = leží celý mimo.</summary>
        private static Zone Between(Vector2Int a, Vector2Int b)
        {
            var world = ClusterManager.Instance.activeWorld;
            int left = Math.Max(Math.Min(a.x, b.x), world.WorldOffset.x), bottom = Math.Max(Math.Min(a.y, b.y), world.WorldOffset.y);
            int right = Math.Min(Math.Max(a.x, b.x), world.WorldOffset.x + world.WorldSize.x - 1);
            int top = Math.Min(Math.Max(a.y, b.y), world.WorldOffset.y + world.WorldSize.y - 1);
            return left > right || bottom > top ? null
                : new Zone { Name = "", WorldId = world.id, X = left, Y = bottom, W = right - left + 1, H = top - bottom + 1 };
        }

        private static Vector2Int MouseCell()
        {
            var world = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            return new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
        }

        private void OnGUI()
        {
            if (!IsOn || Camera.main == null)
                return;
            if (styles == null)
                styles = new OverlayStyles();
            // Před oknem s polem: textové pole by Esc a Enter spolklo.
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                pending = draft != null ? (System.Action)(() => draft = null) : Toggle;
                e.Use();
            }
            else if (e.type == EventType.KeyDown && draft != null && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                pending = SaveDraft;
                e.Use();
            }

            if (e.type == EventType.Repaint)
            {
                foreach (var zone in Zones.Where(IsHere))
                    DrawZone(zone, zone.Name, ZoneColor);
                var drawn = draft ?? (dragStart == null ? null : Between(dragStart.Value, MouseCell()));
                if (drawn != null)
                    DrawZone(drawn, drawn.Name, DraftColor);
            }
            panel = GUILayout.Window(WindowId, panel, DrawPanel, "Oblasti pro Clauda", styles.Window, GUILayout.Width(PanelWidth));
        }

        private static bool IsHere(Zone zone) => zone.WorldId == ClusterManager.Instance.activeWorldId;

        private void DrawZone(Zone zone, string name, Color color)
        {
            var rect = Painter.ToScreen(zone.X, zone.Y, zone.W, zone.H);
            Painter.Fill(rect, new Color(color.r, color.g, color.b, 0.15f));
            Painter.Frame(rect, color, 2f);
            styles.DrawTag(new Vector2(rect.x, rect.y), $"{name} {zone.W}×{zone.H}".Trim(), color);
        }

        /// <summary>Obsah panelu: pojmenování nové oblasti, nebo seznam hotových.</summary>
        private void DrawPanel(int id)
        {
            if (draft != null)
            {
                GUILayout.Label($"Co má v oblasti {draft.W}×{draft.H} být?", styles.Text);
                GUI.SetNextControlName(NameField);
                draft.Name = GUILayout.TextField(draft.Name, MaxNameLength);
                if (focusName)
                {
                    GUI.FocusControl(NameField);
                    focusName = false;
                }
                GUILayout.BeginHorizontal();
                GUI.enabled = draft.Name.Trim().Length > 0;
                if (GUILayout.Button("Uložit"))
                    pending = SaveDraft;
                GUI.enabled = true;
                if (GUILayout.Button("Zahodit"))
                    pending = () => draft = null;
                GUILayout.EndHorizontal();
                return;
            }

            GUILayout.Label("Tažením myši vyznač místo, pak ho pojmenuj (např. koupelna).", styles.Text);
            foreach (var zone in Zones.Where(IsHere).ToList())
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{zone.Name} ({zone.W}×{zone.H})", styles.Text);
                if (GUILayout.Button("Smazat", GUILayout.Width(70f)))
                    pending = () => Remove(zone);
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Zavřít (Esc)"))
                pending = Toggle;
            GUI.DragWindow();
        }

        /// <summary>Uloží vyznačenou oblast; stejné jméno na stejném asteroidu nahradí, ať je jednoznačné.</summary>
        private void SaveDraft()
        {
            if (draft == null || draft.Name.Trim().Length == 0)
                return;
            draft.Name = draft.Name.Trim();
            zones.RemoveAll(z => z.WorldId == draft.WorldId && string.Equals(z.Name, draft.Name, StringComparison.CurrentCultureIgnoreCase));
            zones.Add(draft);
            draft = null;
            panel.height = 0f;
            ZoneStore.Save(zones);
        }

        private void Remove(Zone zone)
        {
            zones.Remove(zone);
            panel.height = 0f; // GUILayout okno samo jen roste
            ZoneStore.Save(zones);
        }
    }
}
