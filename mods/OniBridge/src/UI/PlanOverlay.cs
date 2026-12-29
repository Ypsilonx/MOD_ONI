using System.Linq;
using OniBridge.Plans;
using OniBridge.Queries;
using UnityEngine;

namespace OniBridge.UI
{
    /// <summary>
    /// Plán stavby nakreslený přes hru: obrysy s ikonami budov, panel s krokem a souřadnice políčka pod kurzorem.
    /// Jen kreslí, do kolonie nezasahuje.
    /// </summary>
    internal sealed class PlanOverlay : MonoBehaviour
    {
        // --- Nastavení k doladění podle sebe ---
        /// <summary>Ctrl+Shift+klávesa: schovat / ukázat plán.</summary>
        private const KeyCode PlanKey = KeyCode.K;
        /// <summary>Ctrl+Shift+klávesa: souřadnice nahoře uprostřed.</summary>
        private const KeyCode CoordsKey = KeyCode.X;
        private const float PanelWidth = 360f;
        private const float PanelX = 20f;
        private const float PanelY = 160f;
        /// <summary>Vzdálenost souřadnic od horního okraje obrazovky.</summary>
        private const float CoordsTop = 8f;
        /// <summary>Tlačítko „Zobrazit plán“: velikost a odstup od pravého dolního rohu (pod ním jsou nástroje hry).</summary>
        private const float ShowButtonWidth = 150f;
        private const float ShowButtonHeight = 34f;
        private const float ShowButtonRight = 20f;
        private const float ShowButtonBottom = 170f;
        /// <summary>Tlačítko povolení zásahů je nad tlačítkem „Zobrazit plán“ s touto mezerou.</summary>
        private const float ButtonGap = 6f;
        private static readonly Color ReadyColor = new Color(0.35f, 0.95f, 0.45f);
        private static readonly Color ConflictColor = new Color(1f, 0.30f, 0.30f);
        private static readonly Color BlockedColor = new Color(1f, 0.62f, 0.20f);
        private static readonly Color OrderedColor = new Color(0.40f, 0.70f, 1f);
        private static readonly Color DoneColor = new Color(0.65f, 0.65f, 0.65f);
        private static readonly Color MarkColor = new Color(1f, 0.95f, 0.40f);
        /// <summary>Neprůhlednost ikony budovy v obrysu.</summary>
        private const float GhostAlpha = 0.65f;
        // ---

        private const int WindowId = 0x0B1D;

        private PlanTracker tracker;
        /// <summary>Po načtení hry je plán skrytý, ukáže ho až hráč tlačítkem nebo nový plán.</summary>
        private bool planVisible;
        /// <summary>Je přes hru otevřené menu nebo celoobrazovkové okno? OnGUI kreslí nad vším, proto se vrstva schová.</summary>
        private bool menuOpen;
        /// <summary>Uložený plán se načítá až v prvním Update, kdy už kolonie opravdu stojí.</summary>
        private bool restored;
        private bool coordsVisible = true;
        private Rect panel = new Rect(PanelX, PanelY, PanelWidth, 0f);
        /// <summary>Akce tlačítka odložená do Update: uprostřed OnGUI se nesmí změnit počet prvků.</summary>
        private System.Action pending;

        private bool checksVisible;
        private OverlayStyles styles;

        /// <summary>Vrstva v načtené kolonii, null v menu.</summary>
        public static PlanOverlay Current { get; private set; }

        /// <summary>Smí Claude měnit kolonii? Vrstva vzniká při každém načtení, takže výchozí stav je vždy vypnuto.</summary>
        public bool ActionsAllowed { get; private set; }

        /// <summary>Zobrazený plán, null = žádný.</summary>
        public BuildPlan Plan { get; private set; }

        /// <summary>Zakrývá hru menu? Pak se nic z mostu nekreslí.</summary>
        public static bool IsMenuOpen => Current == null || Current.menuOpen;

        /// <summary>Je myš nad panelem plánu nebo některým tlačítkem mostu? Pak klik nepatří hře.</summary>
        public static bool IsMouseOverPanel =>
            Current != null && !Current.menuOpen && (ActionsButtonRect.Contains(Painter.MousePosition()) || ZonesButtonRect.Contains(Painter.MousePosition())
                || (Current.IsPlanShown ? Current.panel : ShowButtonRect).Contains(Painter.MousePosition()));

        /// <summary>Je plán pro asteroid, na který se hráč dívá? Jinde se nekreslí.</summary>
        private bool IsPlanHere =>
            Plan != null && ClusterManager.Instance != null && ClusterManager.Instance.activeWorldId == Plan.WorldId;

        private bool IsPlanShown => IsPlanHere && planVisible;

        private static Rect ShowButtonRect => new Rect(
            Screen.width - ShowButtonRight - ShowButtonWidth, Screen.height - ShowButtonBottom - ShowButtonHeight,
            ShowButtonWidth, ShowButtonHeight);

        private static Rect ActionsButtonRect
        {
            get
            {
                var rect = ShowButtonRect;
                rect.y -= ShowButtonHeight + ButtonGap;
                return rect;
            }
        }

        /// <summary>Tlačítko režimu oblastí, nad přepínačem zásahů.</summary>
        private static Rect ZonesButtonRect
        {
            get
            {
                var rect = ActionsButtonRect;
                rect.y -= ShowButtonHeight + ButtonGap;
                return rect;
            }
        }

        private void Awake() => Current = this;

        /// <summary>Uvolní texturu, je to nativní objekt a vrstva vzniká při každém načtení savu.</summary>
        private void OnDestroy()
        {
            styles?.Dispose();
            if (Current == this)
                Current = null;
        }

        /// <summary>Nastaví nový plán, null ho odstraní.</summary>
        public void SetPlan(BuildPlan plan)
        {
            // Nejdřív vyhodnotit: když to selže, zůstane zobrazený předchozí plán.
            tracker = plan == null ? null : new PlanTracker(plan);
            Plan = plan;
            planVisible = true;
            panel.height = 0f;
            restored = true; // nový plán má přednost před uloženým
            PlanStore.Save(plan);
        }

        /// <summary>Najede kamerou na střed aktuálního kroku.</summary>
        public void FocusCurrentStep()
        {
            var spots = Plan.CurrentStep.Items.SelectMany(i => i.Spots).ToList();
            float x = (spots.Min(s => s.X) + spots.Max(s => s.X + s.Width)) / 2f;
            float y = (spots.Min(s => s.Y) + spots.Max(s => s.Y + s.Height)) / 2f;
            CameraController.Instance.CameraGoTo(new Vector3(x, y), 2f, false);
        }

        /// <summary>Zkratky, odložené akce a sledování postupu.</summary>
        private void Update()
        {
            if (!restored && ColonyGuard.IsLoaded)
                Restore();

            var action = pending;
            pending = null;
            action?.Invoke();

            menuOpen = ReadMenuOpen();
            if (menuOpen)
                return;

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (ctrl && shift && Input.GetKeyDown(PlanKey))
                planVisible = !planVisible;
            if (ctrl && shift && Input.GetKeyDown(CoordsKey))
                coordsVisible = !coordsVisible;

            if (IsPlanShown)
                tracker.Tick(Time.unscaledTime);
        }

        /// <summary>Menu hry (Esc), modální okno, nebo výzkum, dovednosti a mapa hvězd přes celou obrazovku.</summary>
        private static bool ReadMenuOpen() =>
            (PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy)
            || (CameraController.Instance != null && CameraController.Instance.DisableUserCameraControl)
            || (ManagementMenu.Instance != null && ManagementMenu.Instance.IsFullscreenUIActive());

        /// <summary>Vrátí plán uložený pro tuto kolonii.</summary>
        private void Restore()
        {
            restored = true;
            var plan = PlanStore.Load();
            if (plan == null)
                return;
            tracker = new PlanTracker(plan);
            Plan = plan;
            Debug.Log($"{OniBridgeMod.LogPrefix} Obnoven plán „{plan.Title}“, krok {plan.Current + 1}/{plan.Steps.Count}");
        }

        /// <summary>Přejde na jiný krok a ukáže ho.</summary>
        private void GoToStep(int index)
        {
            Plan.Current = index;
            panel.height = 0f; // GUILayout okno samo jen roste
            PlanStore.Save(Plan);
            FocusCurrentStep();
        }

        private void OnGUI()
        {
            if (menuOpen)
                return;
            if (styles == null)
                styles = new OverlayStyles();
            if (Event.current.type == EventType.Repaint && Camera.main != null)
            {
                if (IsPlanShown)
                    DrawSpots();
                if (coordsVisible)
                    DrawCoords();
            }
            DrawActionsButton();
            if (GUI.Button(ZonesButtonRect, "Vyznačit oblast") && ZoneOverlay.Current != null)
                pending = ZoneOverlay.Current.Toggle;
            if (IsPlanShown)
                panel = GUILayout.Window(WindowId, panel, DrawPanel, Plan.Title, styles.Window, GUILayout.Width(PanelWidth));
            else
                DrawShowButton();
        }

        /// <summary>Vrátí skrytý plán. Bez plánu zůstává vidět zašedlé, ať je jasné, že se jen není co zobrazit.</summary>
        private void DrawShowButton()
        {
            GUI.enabled = IsPlanHere;
            string label = IsPlanHere ? "Zobrazit plán" : Plan == null ? "Žádný plán" : "Plán je jinde";
            if (GUI.Button(ShowButtonRect, label))
                pending = () => planVisible = true;
            GUI.enabled = true;
        }

        /// <summary>Přepínač zásahů; zapnutý je výrazně oranžový, ať se na něj nezapomene.</summary>
        private void DrawActionsButton()
        {
            var before = GUI.backgroundColor;
            if (ActionsAllowed)
                GUI.backgroundColor = BlockedColor;
            string label = ActionsAllowed ? "Claude: smí měnit" : "Claude: jen čte";
            if (GUI.Button(ActionsButtonRect, label, ActionsAllowed ? styles.SolidButton : GUI.skin.button))
                pending = () => ActionsAllowed = !ActionsAllowed;
            GUI.backgroundColor = before;
        }

        /// <summary>Obrysy: aktuální krok výrazně s ikonami, ostatní nedokončené jen slabě.</summary>
        private void DrawSpots()
        {
            for (int i = 0; i < Plan.Steps.Count; i++)
            {
                bool current = i == Plan.Current;
                int number = 0;
                foreach (var item in Plan.Steps[i].Items)
                {
                    number++;
                    bool labeled = false;
                    foreach (var spot in item.Spots)
                    {
                        if (spot.State == ItemState.Done)
                            continue;
                        var rect = Painter.ToScreen(spot.X, spot.Y, spot.Width, spot.Height);
                        if (!rect.Overlaps(new Rect(0, 0, Screen.width, Screen.height)))
                            continue;
                        var color = ColorOf(item, spot.State);
                        if (!current)
                        {
                            Painter.Frame(rect, new Color(color.r, color.g, color.b, 0.35f), 1f);
                            continue;
                        }
                        Painter.Fill(rect, new Color(color.r, color.g, color.b, 0.15f));
                        if (item.Def != null)
                            Painter.Icon(rect, item.Def, GhostAlpha);
                        Painter.Frame(rect, color, 2f);
                        if (!labeled)
                            styles.DrawTag(new Vector2(rect.x, rect.y), $"{number}. {item.Name}", color);
                        labeled = true;
                    }
                }
            }
        }

        /// <summary>Souřadnice políčka pod kurzorem nahoře uprostřed obrazovky, aby o něm šlo mluvit s Claudem.</summary>
        private void DrawCoords()
        {
            var mouse = Painter.MousePosition();
            if (IsMouseOverPanel || !new Rect(0, 0, Screen.width, Screen.height).Contains(mouse))
                return;
            var world = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            string label = $"{Mathf.FloorToInt(world.x)}, {Mathf.FloorToInt(world.y)}";
            var size = styles.Tag.CalcSize(new GUIContent(label));
            // DrawTag bere levý dolní roh.
            styles.DrawTag(new Vector2((Screen.width - size.x) / 2f, CoordsTop + size.y + 2f), label, Color.white);
        }

        /// <summary>Obsah panelu: krok, co postavit a tlačítka.</summary>
        private void DrawPanel(int id)
        {
            var step = Plan.CurrentStep;
            string conflicts = string.Join(", ", Plan.Steps.Select((s, i) => s.HasConflict ? (i + 1).ToString() : null).Where(n => n != null));
            if (conflicts.Length > 0)
                GUILayout.Label($"<b><color=#{ColorUtility.ToHtmlStringRGB(ConflictColor)}>Něco překáží, krok: {conflicts}</color></b>", styles.Text);
            GUILayout.Label($"<b>Krok {Plan.Current + 1}/{Plan.Steps.Count}: {step.Title}</b>", styles.Text);
            if (!string.IsNullOrEmpty(step.Text))
                GUILayout.Label(step.Text, styles.Text);
            for (int i = 0; i < step.Items.Count; i++)
            {
                var item = step.Items[i];
                string count = item.Spots.Count > 1 && item.Action != ItemAction.Mark ? $" {item.DoneCount}/{item.Spots.Count}" : "";
                string rotation = item.Orientation == Orientation.Neutral ? "" : " (otočit klávesou O)";
                string note = string.IsNullOrEmpty(item.Note) ? "" : $"\n   {item.Note}";
                string hex = ColorUtility.ToHtmlStringRGB(ColorOf(item, item.State));
                GUILayout.Label($"<color=#{hex}>{i + 1}. {item.Name}{count}{rotation}: {StateText(item)}</color>{note}", styles.Text);
            }

            if (Plan.Checks.Count > 0)
            {
                if (GUILayout.Button(checksVisible ? "Skrýt kontrolu návrhu" : "Co Claude ověřil"))
                    pending = () =>
                    {
                        checksVisible = !checksVisible;
                        panel.height = 0f;
                    };
                if (checksVisible)
                    foreach (string check in Plan.Checks)
                        GUILayout.Label(check, styles.Text);
            }

            GUILayout.BeginHorizontal();
            GUI.enabled = Plan.Current > 0;
            if (GUILayout.Button("◄ Zpět"))
                pending = () => GoToStep(Plan.Current - 1);
            GUI.enabled = true;
            if (GUILayout.Button("Ukázat"))
                pending = FocusCurrentStep;
            GUI.enabled = Plan.Current < Plan.Steps.Count - 1;
            if (GUILayout.Button(step.IsDone ? "Hotovo, další ►" : "Další ►"))
                pending = () => GoToStep(Plan.Current + 1);
            GUI.enabled = true;
            if (GUILayout.Button("Skrýt"))
                pending = () => planVisible = false;
            GUILayout.EndHorizontal();
            GUILayout.Label($"<size={OverlayStyles.FontSize - 3}>Ctrl+Shift+{PlanKey} plán, Ctrl+Shift+{CoordsKey} souřadnice</size>", styles.Text);
            GUI.DragWindow();
        }

        /// <summary>Stav položky slovy.</summary>
        private static string StateText(PlanItem item)
        {
            if (item.Action == ItemAction.Mark)
                return "tady";
            switch (item.State)
            {
                case ItemState.Done: return "hotovo";
                case ItemState.Ordered: return "zadáno, čeká na dupliňáky";
                case ItemState.Ready: return item.Action == ItemAction.Dig ? "zadej kopání" : "můžeš stavět";
                case ItemState.Conflict: return "KOLIZE (" + item.Reason + ")";
                default: return "zatím nejde (" + (item.Reason ?? "ověřuji") + ")";
            }
        }

        private static Color ColorOf(PlanItem item, ItemState state)
        {
            if (item.Action == ItemAction.Mark)
                return MarkColor;
            switch (state)
            {
                case ItemState.Done: return DoneColor;
                case ItemState.Ordered: return OrderedColor;
                case ItemState.Ready: return ReadyColor;
                case ItemState.Conflict: return ConflictColor;
                default: return BlockedColor;
            }
        }

    }
}
