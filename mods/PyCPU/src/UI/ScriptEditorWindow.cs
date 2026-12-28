using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PyCPU
{
    /// <summary>
    /// Editor skriptu přímo ve hře (IMGUI okno): vlevo kód s čísly řádků, vpravo záložky Stav, Knihovna a Nápověda. Jedno okno pro všechna CPU.
    /// Vzniká při prvním otevření a zaniká se hrou; zavřené je vypnuté (enabled = false), takže nic nekreslí.
    /// Klávesy a myš do hry nepouští <c>KInputController_QueueButtonEvent_Patch</c> a <see cref="ClickShield"/>.
    /// </summary>
    public class ScriptEditorWindow : MonoBehaviour
    {
        // --- Nastavení k doladění podle sebe ---
        /// <summary>Výchozí velikost okna (pak se dá měnit tažením za pravý dolní roh).</summary>
        private const float WindowWidth = 1150f;
        private const float WindowHeight = 700f;
        /// <summary>Šířka pravého sloupce se záložkami a velikost jeho písma.</summary>
        private const float SideWidth = 340f;
        private const int SideFontSize = 13;
        /// <summary>Velikost písma kódu.</summary>
        private const int CodeFontSize = 16;
        /// <summary>Písmo kódu (musí být neproporcionální a nainstalované ve Windows).</summary>
        private const string CodeFont = "Consolas";
        /// <summary>Barvy: okno, podklad kódu, čísla řádků, řádek s chybou. Barvy kódu jsou v CodePainter.</summary>
        private static readonly Color WindowColor = new Color(0.11f, 0.12f, 0.15f, 0.98f);
        private static readonly Color CodeBackColor = new Color(0.07f, 0.08f, 0.10f, 1f);
        private static readonly Color LineNumberColor = new Color(0.45f, 0.48f, 0.54f);
        private static readonly Color ErrorLineColor = new Color(0.45f, 0.12f, 0.12f);
        /// <summary>Barvy pravého sloupce: nadpisy, chyba skriptu.</summary>
        private static readonly Color HeaderColor = new Color(0.55f, 0.75f, 0.95f);
        private static readonly Color ErrorColor = new Color(1f, 0.5f, 0.5f);
        // ---

        private const int WindowId = 0x0C90;

        /// <summary>Začátek jmen všech textových polí okna; podle něj se pozná, že klávesy patří editoru.</summary>
        internal const string ControlPrefix = "PyCpuEditor";
        private const string CodeControl = ControlPrefix + "Code";
        private const float MinWindowWidth = 750f;
        private const float MinWindowHeight = 250f;
        private const float RunButtonWidth = 90f;
        private const float ResizeHandleSize = 20f;
        private const float TitleBarHeight = 24f;

        /// <summary>Okno aktuální hry, null před prvním otevřením.</summary>
        private static ScriptEditorWindow current;

        private PyCpu cpu;
        private ScriptDraft draft;

        private DraftRescue rescue;

        /// <summary>Rozepsané skripty jiných CPU, aby je přepnutí editoru nezahodilo (i s kroky zpět).</summary>
        private readonly Dictionary<PyCpu, KeyValuePair<ScriptDraft, DraftRescue>> otherDrafts =
            new Dictionary<PyCpu, KeyValuePair<ScriptDraft, DraftRescue>>();

        /// <summary>Zdroják CPU, se kterým už se editor srovnal; nová instance znamená změnu.</summary>
        private string seenSource;

        private readonly ScriptInfoPanel info = new ScriptInfoPanel();
        private ScriptLibraryPanel library;
        private string help;
        private Vector2 helpScroll;

        /// <summary>Vybraná záložka: index do <see cref="ModStrings.EditorTabs"/>.</summary>
        private int tab;
        private const int LibraryTab = 1;
        private const int HelpTab = 2;

        /// <summary>
        /// Akce z tlačítka odložená do Update. Uprostřed OnGUI by změnila počet prvků a Unity by hodila výjimku.
        /// </summary>
        private System.Action pending;

        /// <summary>Výsledek posledního uložení, null = ukázat nápovědu ke klávesám.</summary>
        private string message;

        private string seenError;
        private int errorLine;

        private Rect windowRect;
        private Vector2 scroll;
        private Vector2 viewSize;
        private bool resizing;

        /// <summary>Kurzor je v kódu nebo v políčku ručního vstupu, klávesy patří editoru.</summary>
        private bool typing;

        /// <summary>Kurzor je přímo v kódu.</summary>
        private bool inCode;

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
        private GUIStyle headerStyle;
        private GUIStyle bodyStyle;
        private GUIStyle errorStyle;
        private CodePainter painter;
        private Font font;
        private Texture2D windowBack;
        private Texture2D codeBack;
        private Texture2D errorBack;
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
            info.ClearManualInputs(null);
            library = new ScriptLibraryPanel(action => pending = action, () => draft.Text, InsertFromLibrary, () => cpu.IsEditable);
            try
            {
                help = File.ReadAllText(Path.Combine(ScriptFiles.ModFolder, "editor_help.txt")).Replace("\r\n", "\n");
            }
            catch (Exception e)
            {
                help = e.Message;
            }
        }

        /// <summary>Načte skript CPU a zobrazí okno. Rozepsaný text každého CPU zůstává.</summary>
        private void Show(PyCpu target)
        {
            message = null;
            if (cpu != target)
            {
                if (cpu != null)
                {
                    rescue.Update(cpu.ScriptPath, draft, now: true);
                    if (draft.IsDirty)
                        otherDrafts[cpu] = new KeyValuePair<ScriptDraft, DraftRescue>(draft, rescue);
                }
                info.ClearManualInputs(cpu);
                cpu = target;
                if (otherDrafts.TryGetValue(target, out KeyValuePair<ScriptDraft, DraftRescue> other))
                {
                    draft = other.Key;
                    rescue = other.Value;
                    otherDrafts.Remove(target);
                }
                else
                {
                    draft = new ScriptDraft(target.Source);
                    rescue = new DraftRescue();
                    if (rescue.Restore(target.ScriptPath, draft))
                        message = ModStrings.EditorRestored;
                }
                library.Open(target.ScriptName);
                seenSource = null;
                scroll = Vector2.zero;
                lastCursor = -1;
            }
            pending = null;
            releaseFocus = true;
            // Okno odsunuté mimo obrazovku (nebo po změně rozlišení) by jinak nešlo chytit za titulek.
            windowRect.width = Mathf.Min(windowRect.width, Screen.width);
            windowRect.height = Mathf.Min(windowRect.height, Screen.height);
            windowRect.x = Mathf.Clamp(windowRect.x, 0, Screen.width - windowRect.width);
            windowRect.y = Mathf.Clamp(windowRect.y, 0, Screen.height - windowRect.height);
            enabled = true;
            info.Invalidate();
            Sync();
        }

        /// <summary>Zavře okno na Esc nebo když CPU zmizí, po kliknutí mimo okno vrátí klávesy hře.</summary>
        private void Update()
        {
            if (cpu == null || Input.GetKeyDown(KeyCode.Escape))
            {
                enabled = false;
                return;
            }
            if (pending != null)
            {
                System.Action action = pending;
                pending = null;
                action();
                // Akce okno zavřela: nezapínat znovu plochu, kterou OnDisable právě vypnul.
                if (!enabled)
                    return;
            }
            Sync();
            rescue.Update(cpu.ScriptPath, draft, now: false);
            shield.SetRect(windowRect);
            bool clicked = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
            if (typing && clicked && !BlocksMouse)
            {
                typing = inCode = false;
                releaseFocus = true;
            }
        }

        /// <summary>Srovná editor se skriptem CPU (změna z VS Code nebo knihovny) a obnoví pravý sloupec.</summary>
        private void Sync()
        {
            if (!ReferenceEquals(cpu.Source, seenSource))
            {
                seenSource = cpu.Source;
                if (draft.Sync(seenSource))
                    TextReplaced();
            }
            if (!ReferenceEquals(cpu.Error, seenError))
            {
                seenError = cpu.Error;
                errorLine = CodeEditing.ErrorLine(seenError);
            }
            info.Refresh(cpu);
        }

        /// <summary>Text se vyměnil celý: pozice kurzoru už neplatí.</summary>
        private void TextReplaced()
        {
            releaseFocus = true;
            lastCursor = -1;
        }

        /// <summary>Nahradí text v editoru skriptem z knihovny; jde vrátit, CPU se změní a přejmenuje až po uložení.</summary>
        private void InsertFromLibrary(string name, string text)
        {
            draft.InsertFromLibrary(name, text);
            TextReplaced();
            message = string.Format(ModStrings.EditorInserted, name);
        }

        /// <summary>Uloží skript do souboru a načte ho. Když se soubor mezitím změnil jinde, nejdřív se zeptá.</summary>
        /// <returns>True, když je uloženo.</returns>
        private bool Save()
        {
            // Při pauze hra soubor nehlídá, proto se před přepsáním porovná přímo s diskem.
            string onDisk = cpu.ReadFile();
            if (onDisk != null && draft.Sync(onDisk))
                TextReplaced();
            if (draft.External != null)
                return false;
            string error = cpu.SaveSource(draft.Text, draft.NewName);
            message = error == null ? ModStrings.EditorSaved : string.Format(ModStrings.EditorSaveFailed, error);
            if (error == null)
            {
                draft.MarkSaved();
                info.Invalidate();
            }
            return error == null;
        }

        /// <summary>
        /// Spustit a Krok u zastaveného CPU pracují s tím, co je v editoru: rozepsaný text nejdřív uloží. Uložení zároveň
        /// znovu načte skript zastavený chybou. Po pauze se jen pokračuje v běžícím kódu.
        /// </summary>
        /// <param name="action">Co s CPU udělat, když je uloženo.</param>
        private void SaveAnd(System.Action action)
        {
            if (cpu.IsEditable && (draft.IsDirty || draft.NewName != null || cpu.Error != null) && !Save())
                return;
            action();
            message = SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.IsPaused
                ? ModStrings.EditorGamePaused : null;
            info.Invalidate();
        }

        /// <summary>Konflikt: nechat text z editoru. Verze ze souboru jde do koše, aby se neztratila.</summary>
        private void KeepMine()
        {
            string error = cpu.BackupFile();
            if (error != null)
            {
                message = string.Format(ModStrings.EditorSaveFailed, error);
                return;
            }
            draft.KeepMine();
            message = ModStrings.EditorKeptMine;
        }

        /// <summary>Zavřené okno nesmí dál blokovat vstup do hry.</summary>
        private void OnDisable()
        {
            typing = inCode = false;
            info.ClearManualInputs(cpu);
            // Při ukončení hry už může být budova zničená (cpu == null), cestu ke skriptu ale pořád zná.
            if (rescue != null)
                rescue.Update(cpu.ScriptPath, draft, now: true);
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
            Destroy(errorBack);
        }

        /// <summary>Vykreslí okno.</summary>
        private void OnGUI()
        {
            if (cpu == null)
                return;
            EnsureStyles();
            UpdateResize();
            windowRect = GUI.Window(WindowId, windowRect, DrawWindow,
                string.Format(ModStrings.EditorTitle, draft.NewName ?? cpu.ScriptName,
                    draft.IsDirty || draft.NewName != null ? ModStrings.EditorUnsaved : ""), windowStyle);
        }

        /// <summary>Obsah okna: případný konflikt, kód, pravý sloupec, tlačítka a úchyt velikosti.</summary>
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

            if (draft.External != null)
                DrawConflict();
            DrawRunControls();
            GUILayout.BeginHorizontal();
            DrawCode();
            DrawSide();
            GUILayout.EndHorizontal();
            GUILayout.Label(message ?? (typing ? ModStrings.EditorTyping : ModStrings.EditorIdle));
            DrawButtons();
            GUI.Label(handle, "◢");

            GUI.DragWindow(new Rect(0, 0, windowRect.width, TitleBarHeight));

            if (ev.type == EventType.Repaint)
            {
                string focused = GUI.GetNameOfFocusedControl();
                inCode = focused == CodeControl;
                typing = focused.StartsWith(ControlPrefix);
            }
        }

        /// <summary>Pravý sloupec: přepínač záložek a vybraná záložka.</summary>
        private void DrawSide()
        {
            GUILayout.BeginVertical(GUILayout.Width(SideWidth));
            int clicked = GUILayout.Toolbar(tab, ModStrings.EditorTabs);
            if (clicked != tab)
            {
                pending = () =>
                {
                    tab = clicked;
                    releaseFocus = true;
                    if (tab == LibraryTab)
                        library.Open(cpu.ScriptName);
                };
            }
            if (tab == LibraryTab)
            {
                library.Draw(headerStyle, bodyStyle);
            }
            else if (tab == HelpTab)
            {
                helpScroll = GUILayout.BeginScrollView(helpScroll);
                GUILayout.Label(help, bodyStyle);
                GUILayout.EndScrollView();
            }
            else
            {
                info.Draw(cpu, headerStyle, bodyStyle, errorStyle);
            }
            GUILayout.EndVertical();
        }

        /// <summary>Horní řada: spuštění, pauza, krok po ticích a zastavení tohoto CPU.</summary>
        private void DrawRunControls()
        {
            PyCpuState state = cpu.State;
            bool runs = state == PyCpuState.Running || state == PyCpuState.Sleeping;
            GUILayout.BeginHorizontal();
            GUI.enabled = !runs;
            if (GUILayout.Button(ModStrings.EditorRun, GUILayout.Width(RunButtonWidth)))
                pending = () => SaveAnd(cpu.Run);
            GUI.enabled = runs;
            if (GUILayout.Button(ModStrings.EditorPause, GUILayout.Width(RunButtonWidth)))
                pending = cpu.Pause;
            GUI.enabled = true;
            if (GUILayout.Button(ModStrings.EditorStep, GUILayout.Width(RunButtonWidth)))
                pending = () => SaveAnd(cpu.Step);
            GUI.enabled = state != PyCpuState.Halted;
            if (GUILayout.Button(ModStrings.EditorStop, GUILayout.Width(RunButtonWidth)))
                pending = cpu.Halt;
            GUI.enabled = true;
            GUILayout.Space(10);
            string status = PyCpuStatusItems.StatusText(cpu);
            if (!cpu.IsEditable)
                status += draft.IsDirty ? ModStrings.EditorLockedUnsaved : ModStrings.EditorLocked;
            GUILayout.Label(status);
            GUILayout.EndHorizontal();
        }

        /// <summary>Dotaz, kterou verzi nechat, když se soubor změnil jinde a v editoru je neuložený text.</summary>
        private void DrawConflict()
        {
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label(ModStrings.EditorConflict);
            if (GUILayout.Button(ModStrings.EditorKeepMine, GUILayout.ExpandWidth(false)))
                pending = KeepMine;
            if (GUILayout.Button(ModStrings.EditorTakeExternal, GUILayout.ExpandWidth(false)))
                pending = () => { draft.TakeExternal(); TextReplaced(); };
            GUILayout.EndHorizontal();
        }

        /// <summary>Spodní řada tlačítek.</summary>
        private void DrawButtons()
        {
            GUILayout.BeginHorizontal();
            GUI.enabled = cpu.IsEditable;
            if (GUILayout.Button(ModStrings.EditorSave))
                pending = () => Save();
            GUI.enabled = cpu.IsEditable && draft.History.CanUndo;
            if (GUILayout.Button(ModStrings.EditorUndo))
                pending = () =>
                {
                    int cursor = 0, anchor = 0;
                    if (draft.Undo(false, ref cursor, ref anchor))
                        TextReplaced();
                };
            GUI.enabled = draft.IsDirty;
            if (GUILayout.Button(ModStrings.EditorRevert))
                pending = () => { draft.Revert(); TextReplaced(); };
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(ModStrings.EditorRestart))
                pending = () => { cpu.Restart(); info.Invalidate(); };
            if (GUILayout.Button(ModStrings.ButtonEdit))
                pending = cpu.OpenInEditor;
            if (GUILayout.Button(ModStrings.EditorClose, GUILayout.Width(80)))
                pending = () => enabled = false;
            GUILayout.Space(ResizeHandleSize);
            GUILayout.EndHorizontal();
        }

        /// <summary>Klávesy, které textové pole IMGUI neumí. Musí proběhnout dřív, než je dostane pole.</summary>
        private void HandleKey(Event ev)
        {
            // Input.GetKeyDown v Update Esc neuvidí: Unity klávesy při psaní do textového pole schová.
            if (ev.keyCode == KeyCode.Escape)
            {
                pending = () => enabled = false;
                ev.Use();
                return;
            }
            if (ev.control && ev.keyCode == KeyCode.S)
            {
                if (cpu.IsEditable)
                    pending = () => Save();
                ev.Use();
                return;
            }
            message = null;
            if (!inCode)
                return;
            if (!cpu.IsEditable)
            {
                if (!IsReadOnlyKey(ev))
                    ev.Use();
                return;
            }
            TextEditor editor = CurrentTextEditor();
            int cursor = Mathf.Min(editor.cursorIndex, draft.Text.Length);
            int anchor = Mathf.Min(editor.selectIndex, draft.Text.Length);
            int oldCursor = cursor, oldAnchor = anchor;
            if (ev.keyCode == KeyCode.Tab)
                draft.Change(CodeEditing.Tab(draft.Text, ref cursor, ref anchor, ev.shift), oldCursor, oldAnchor);
            else if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
                draft.Change(CodeEditing.NewLine(draft.Text, ref cursor, ref anchor), oldCursor, oldAnchor);
            else if (ev.control && (ev.keyCode == KeyCode.Z || ev.keyCode == KeyCode.Y))
                draft.Undo(ev.keyCode == KeyCode.Y || ev.shift, ref cursor, ref anchor);
            else if (ev.character != '\t' && ev.character != '\n') // Tab a Enter přijdou i podruhé jako znak: jen zahodit
                return;
            ev.Use();
            if (editor.text != draft.Text)
                editor.text = draft.Text;
            if (cursor != oldCursor || anchor != oldAnchor)
            {
                editor.cursorIndex = cursor;
                editor.selectIndex = anchor;
            }
        }

        /// <summary>Klávesy povolené v zamčeném kódu: pohyb, výběr a kopírování.</summary>
        private static bool IsReadOnlyKey(Event ev)
        {
            switch (ev.keyCode)
            {
                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                case KeyCode.UpArrow:
                case KeyCode.DownArrow:
                case KeyCode.Home:
                case KeyCode.End:
                case KeyCode.PageUp:
                case KeyCode.PageDown:
                    return true;
                case KeyCode.A:
                case KeyCode.C:
                    return ev.control;
                default:
                    return false;
            }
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
            var content = new GUIContent(draft.Text);
            Rect area = GUILayoutUtility.GetRect(content, codeStyle, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
                DrawCodeBack(area, content);
            GUI.SetNextControlName(CodeControl);
            // Pole je vždy velké jako celý kód, posouvá ho ScrollView. Vlastní posun si ale IMGUI při úpravě textu
            // z HandleKey spočítá podle rozměru 1×1 (tak pole vypadá v události Layout) a kód by poskočil.
            int cursor = 0, anchor = 0;
            if (inCode)
            {
                TextEditor editor = CurrentTextEditor();
                editor.scrollOffset = Vector2.zero;
                cursor = editor.cursorIndex;
                anchor = editor.selectIndex;
            }
            string edited = GUI.TextArea(area, draft.Text, codeStyle);
            if (cpu.IsEditable)
                draft.Change(RemoveCarriageReturns(edited), cursor, anchor);
            if (Event.current.type == EventType.Repaint)
            {
                painter.Draw(area, draft.Text, !cpu.IsEditable);
                FollowCursor(area, content);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint)
                viewSize = GUILayoutUtility.GetLastRect().size;
        }

        /// <summary>Text vložený ze schránky Windows má řádky oddělené \r\n; \r odstraní a posune podle toho kurzor.</summary>
        private static string RemoveCarriageReturns(string text)
        {
            if (text.IndexOf('\r') < 0)
                return text;
            string clean = text.Replace("\r", "");
            TextEditor editor = CurrentTextEditor();
            // Dřívější text \r nemá, všechny jsou tedy ve vložené části před kurzorem.
            int cursor = Mathf.Max(0, editor.cursorIndex - (text.Length - clean.Length));
            editor.text = clean;
            editor.cursorIndex = editor.selectIndex = cursor;
            return clean;
        }

        /// <summary>Podklad kódu a zvýrazněný řádek s chybou; text se kreslí až přes ně.</summary>
        private void DrawCodeBack(Rect area, GUIContent content)
        {
            GUI.DrawTexture(area, codeBack);
            int start = CodeEditing.LineStart(draft.Text, errorLine);
            if (start < 0)
                return;
            float y = codeStyle.GetCursorPixelPosition(area, content, start).y;
            GUI.DrawTexture(new Rect(area.x, y, area.width, codeStyle.lineHeight), errorBack);
        }

        /// <summary>Čísla řádků se skládají znovu, jen když se změní jejich počet.</summary>
        private void UpdateLineNumbers()
        {
            int count = 1;
            foreach (char c in draft.Text)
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
        /// <param name="content">Text pole.</param>
        private void FollowCursor(Rect area, GUIContent content)
        {
            if (!inCode)
                return;
            int cursor = CurrentTextEditor().cursorIndex;
            if (cursor == lastCursor || viewSize.y <= 0)
                return;
            lastCursor = cursor;
            float line = codeStyle.lineHeight;
            // Rezerva pod kurzorem a vpravo od něj zakryje i místo pro posuvníky.
            Vector2 pos = codeStyle.GetCursorPixelPosition(area, content, Mathf.Min(cursor, content.text.Length));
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
            errorBack = SolidTexture(ErrorLineColor);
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
                state.background = null; // podklad kreslí DrawCodeBack, aby šel zvýraznit řádek
                state.textColor = Color.clear; // text kreslí barevně CodePainter
            }
            painter = new CodePainter(codeStyle);

            headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, richText = false };
            headerStyle.normal.textColor = HeaderColor;
            // Bez richText: log, chyby a kód můžou obsahovat znaky < a >.
            bodyStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = SideFontSize, wordWrap = true, richText = false };
            errorStyle = new GUIStyle(bodyStyle);
            errorStyle.normal.textColor = ErrorColor;

            // Stejné odsazení jako kód, jinak by se čísla s řádky nekryla.
            numberStyle = new GUIStyle(codeStyle) { alignment = TextAnchor.UpperRight };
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
