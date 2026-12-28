using UnityEngine;

namespace PyCPU
{
    /// <summary>
    /// Editor skriptu přímo ve hře (IMGUI okno): vlevo čísla řádků, vedle nich kód. Jedno okno pro všechna CPU.
    /// Vzniká při prvním otevření a zaniká se hrou; zavřené je vypnuté (enabled = false), takže nic nekreslí.
    /// Klávesy a myš do hry nepouští <c>KInputController_QueueButtonEvent_Patch</c> a <see cref="ClickShield"/>.
    /// </summary>
    public class ScriptEditorWindow : MonoBehaviour
    {
        // --- Nastavení k doladění podle sebe ---
        /// <summary>Výchozí velikost okna (pak se dá měnit tažením za pravý dolní roh).</summary>
        private const float WindowWidth = 900f;
        private const float WindowHeight = 640f;
        /// <summary>Velikost písma kódu.</summary>
        private const int CodeFontSize = 16;
        /// <summary>Písmo kódu (musí být neproporcionální a nainstalované ve Windows).</summary>
        private const string CodeFont = "Consolas";
        /// <summary>Barvy: okno, podklad kódu, kód, čísla řádků.</summary>
        private static readonly Color WindowColor = new Color(0.11f, 0.12f, 0.15f, 0.98f);
        private static readonly Color CodeBackColor = new Color(0.07f, 0.08f, 0.10f, 1f);
        private static readonly Color CodeColor = new Color(0.86f, 0.88f, 0.91f);
        private static readonly Color LineNumberColor = new Color(0.45f, 0.48f, 0.54f);
        // ---

        private const int WindowId = 0x0C90;
        private const string CodeControl = "PyCpuCode";
        private const float MinWindowWidth = 450f;
        private const float MinWindowHeight = 250f;
        private const float ResizeHandleSize = 20f;
        private const float TitleBarHeight = 24f;

        /// <summary>Okno aktuální hry, null před prvním otevřením.</summary>
        private static ScriptEditorWindow current;

        private PyCpu cpu;
        private string code = "";
        private Rect windowRect;
        private Vector2 scroll;
        private Vector2 viewSize;
        private bool resizing;

        /// <summary>Kurzor je v kódu, klávesy patří editoru.</summary>
        private bool typing;

        /// <summary>
        /// Snímek, ve kterém se okno zavřelo. Do jeho konce se Esc ještě blokuje: jinak by tentýž stisk,
        /// který zavřel editor, otevřel i menu hry.
        /// </summary>
        private int closedFrame = -1;

        /// <summary>Při dalším kreslení odebrat kódu kurzor (klik mimo okno); jinde než v OnGUI to nejde.</summary>
        private bool releaseFocus;

        private int lastCursor = -1;
        private int lineCount;
        private GUIContent lineNumbers;

        private GUIStyle windowStyle;
        private GUIStyle codeStyle;
        private GUIStyle numberStyle;
        private Font font;
        private Texture2D windowBack;
        private Texture2D codeBack;
        private ClickShield shield;

        /// <summary>Mají stisky kláves zůstat v editoru a nejít do hry?</summary>
        public static bool BlocksKeyboard => current != null && current.typing;

        /// <summary>Patří Esc editoru? Platí u otevřeného okna vždy, i když se zrovna nepíše.</summary>
        public static bool BlocksEscape =>
            current != null && (current.enabled || current.closedFrame == Time.frameCount);

        /// <summary>Mají tlačítka myši a kolečko zůstat v editoru? Při změně velikosti i mimo okno.</summary>
        public static bool BlocksMouse =>
            current != null && current.enabled && (current.resizing || current.windowRect.Contains(MousePosition()));

        /// <summary>Otevře editor se skriptem daného CPU.</summary>
        /// <param name="cpu">CPU, jehož skript se má upravovat.</param>
        public static void Open(PyCpu cpu)
        {
            if (current == null)
                current = Game.Instance.gameObject.AddComponent<ScriptEditorWindow>();
            current.Show(cpu);
        }

        /// <summary>Připraví velikost okna (nejvýš na velikost obrazovky) a vycentruje ho.</summary>
        private void Awake()
        {
            float width = Mathf.Min(WindowWidth, Screen.width);
            float height = Mathf.Min(WindowHeight, Screen.height);
            windowRect = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            shield = new ClickShield(transform);
        }

        /// <summary>Načte skript CPU a zobrazí okno. Pro stejné CPU jako minule nechá rozepsaný text být.</summary>
        private void Show(PyCpu target)
        {
            if (cpu != target)
            {
                cpu = target;
                code = (target.Source ?? "").Replace("\r\n", "\n");
                scroll = Vector2.zero;
                lastCursor = -1;
            }
            releaseFocus = true;
            enabled = true;
        }

        /// <summary>Zavře okno na Esc nebo když CPU zmizí, po kliknutí mimo okno vrátí klávesy hře.</summary>
        private void Update()
        {
            if (cpu == null || Input.GetKeyDown(KeyCode.Escape))
            {
                enabled = false;
                return;
            }
            shield.SetRect(windowRect);
            bool clicked = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
            if (typing && clicked && !BlocksMouse)
            {
                typing = false;
                releaseFocus = true;
            }
        }

        /// <summary>Zavřené okno nesmí dál blokovat vstup do hry.</summary>
        private void OnDisable()
        {
            typing = false;
            closedFrame = Time.frameCount;
            resizing = false;
            shield.Hide();
        }

        /// <summary>Uklidí nativní objekty Unity, ty se zničením okna samy nezmizí.</summary>
        private void OnDestroy()
        {
            if (current == this)
                current = null;
            Destroy(font);
            Destroy(windowBack);
            Destroy(codeBack);
        }

        /// <summary>Vykreslí okno.</summary>
        private void OnGUI()
        {
            if (cpu == null)
                return;
            EnsureStyles();
            UpdateResize();
            windowRect = GUI.Window(WindowId, windowRect, DrawWindow,
                string.Format(ModStrings.EditorTitle, cpu.ScriptName), windowStyle);
        }

        /// <summary>Obsah okna: kód, spodní řádek s nápovědou a tlačítkem Zavřít, úchyt velikosti.</summary>
        private void DrawWindow(int id)
        {
            if (releaseFocus)
            {
                releaseFocus = false;
                GUIUtility.keyboardControl = 0;
            }
            Event ev = Event.current;
            if (typing && ev.type == EventType.KeyDown)
                HandleKey(ev);
            // Úchyt se testuje před obsahem, jinak by klik sebral posuvník pod ním.
            var handle = new Rect(windowRect.width - ResizeHandleSize, windowRect.height - ResizeHandleSize,
                ResizeHandleSize, ResizeHandleSize);
            if (ev.type == EventType.MouseDown && ev.button == 0 && handle.Contains(ev.mousePosition))
            {
                resizing = true;
                ev.Use();
            }

            DrawCode();

            GUILayout.BeginHorizontal();
            GUILayout.Label(typing ? ModStrings.EditorTyping : ModStrings.EditorIdle);
            GUILayout.FlexibleSpace();
            bool close = GUILayout.Button(ModStrings.EditorClose, GUILayout.Width(100));
            GUILayout.Space(ResizeHandleSize);
            GUILayout.EndHorizontal();
            GUI.Label(handle, "◢");

            GUI.DragWindow(new Rect(0, 0, windowRect.width, TitleBarHeight));

            if (ev.type == EventType.Repaint)
                typing = GUI.GetNameOfFocusedControl() == CodeControl;
            if (close)
                enabled = false;
        }

        /// <summary>Klávesy, které textové pole IMGUI neumí. Musí proběhnout dřív, než je dostane pole.</summary>
        private void HandleKey(Event ev)
        {
            // Jeden stisk Tab přijde jako dvě události (klávesa a znak); znak se jen zahodí.
            if (ev.keyCode != KeyCode.Tab && ev.character != '\t')
                return;
            if (ev.keyCode == KeyCode.Tab)
            {
                TextEditor editor = CurrentTextEditor();
                int cursor = Mathf.Min(editor.cursorIndex, code.Length);
                int anchor = Mathf.Min(editor.selectIndex, code.Length);
                code = CodeEditing.Tab(code, ref cursor, ref anchor, ev.shift);
                editor.text = code;
                editor.cursorIndex = cursor;
                editor.selectIndex = anchor;
            }
            ev.Use();
        }

        /// <summary>Stav textového pole, ve kterém je kurzor (pozice, výběr).</summary>
        private static TextEditor CurrentTextEditor() =>
            (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);

        /// <summary>Posuvná oblast s čísly řádků a kódem.</summary>
        private void DrawCode()
        {
            UpdateLineNumbers();
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.BeginHorizontal();
            GUILayout.Label(lineNumbers, numberStyle, GUILayout.ExpandWidth(false));
            GUI.SetNextControlName(CodeControl);
            code = GUILayout.TextArea(code, codeStyle, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
                FollowCursor(GUILayoutUtility.GetLastRect());
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint)
                viewSize = GUILayoutUtility.GetLastRect().size;
        }

        /// <summary>Čísla řádků se skládají znovu, jen když se změní jejich počet.</summary>
        private void UpdateLineNumbers()
        {
            int count = 1;
            foreach (char c in code)
                if (c == '\n')
                    count++;
            if (count == lineCount)
                return;
            lineCount = count;
            var sb = new System.Text.StringBuilder();
            for (int i = 1; i <= count; i++)
                sb.Append(i).Append(i < count ? "\n" : "");
            lineNumbers = new GUIContent(sb.ToString());
        }

        /// <summary>Když se kurzor pohne mimo viditelnou část kódu, posune na něj (IMGUI to samo neumí).</summary>
        /// <param name="area">Obdélník textového pole uvnitř posuvné oblasti.</param>
        private void FollowCursor(Rect area)
        {
            if (!typing)
                return;
            int cursor = CurrentTextEditor().cursorIndex;
            if (cursor == lastCursor || viewSize.y <= 0)
                return;
            lastCursor = cursor;
            float line = codeStyle.lineHeight;
            // Rezerva pod kurzorem a vpravo od něj zakryje i místo pro posuvníky.
            Vector2 pos = codeStyle.GetCursorPixelPosition(area, new GUIContent(code), Mathf.Min(cursor, code.Length));
            scroll.y = Mathf.Clamp(scroll.y, pos.y + 3 * line - viewSize.y, Mathf.Max(0, pos.y - line));
            scroll.x = pos.x < viewSize.x - 3 * line ? 0 : Mathf.Clamp(scroll.x, pos.x + 3 * line - viewSize.x, pos.x - line);
        }

        /// <summary>
        /// Během tažení za úchyt nastaví velikost podle myši. Čte Input, protože při rychlém tažení myš okno
        /// opustí a události do něj přestanou chodit.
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
            Vector2 mouse = MousePosition();
            windowRect.width = Mathf.Clamp(mouse.x - windowRect.x, MinWindowWidth, Screen.width);
            windowRect.height = Mathf.Clamp(mouse.y - windowRect.y, MinWindowHeight, Screen.height);
        }

        /// <summary>Pozice myši v souřadnicích GUI (počátek vlevo nahoře, Input ho má vlevo dole).</summary>
        private static Vector2 MousePosition() => new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

        /// <summary>Vytvoří styly; smí se až uvnitř OnGUI, jinde GUI.skin neexistuje.</summary>
        private void EnsureStyles()
        {
            if (codeStyle != null)
                return;
            windowBack = SolidTexture(WindowColor);
            codeBack = SolidTexture(CodeBackColor);
            font = Font.CreateDynamicFontFromOSFont(CodeFont, CodeFontSize);

            windowStyle = new GUIStyle(GUI.skin.window) { fontSize = 15, fontStyle = FontStyle.Bold };
            windowStyle.normal.background = windowBack;
            windowStyle.onNormal.background = windowBack; // okno s fokusem

            codeStyle = new GUIStyle(GUI.skin.textArea)
            {
                font = font, fontSize = CodeFontSize, wordWrap = false, richText = false,
            };
            foreach (GUIStyleState state in new[] { codeStyle.normal, codeStyle.hover, codeStyle.focused, codeStyle.active })
            {
                state.background = codeBack;
                state.textColor = CodeColor;
            }
            // Stejné odsazení jako kód, jinak by se čísla s řádky nekryla.
            numberStyle = new GUIStyle(codeStyle) { alignment = TextAnchor.UpperRight };
            numberStyle.normal.background = null;
            numberStyle.hover.background = null;
            numberStyle.normal.textColor = LineNumberColor;
            numberStyle.hover.textColor = LineNumberColor;
        }

        /// <summary>Textura 1×1 jedné barvy pro pozadí stylů.</summary>
        private static Texture2D SolidTexture(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
