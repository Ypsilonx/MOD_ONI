using System;
using System.Collections.Generic;
using UnityEngine;

namespace PyCPU
{
    /// <summary>
    /// Záložka Knihovna v editoru: uložení kódu z editoru do knihovny, seznam skriptů s náhledem a vložení do editoru.
    /// Vložený kód je jen rozepsaný text (jde vrátit), skript CPU přepíše až uložení.
    /// </summary>
    internal sealed class ScriptLibraryPanel
    {
        private readonly System.Action<System.Action> defer;
        private readonly Func<string> editorText;
        private readonly System.Action<string, string> insert;
        private readonly Func<bool> canInsert;

        private List<string> names = new List<string>();
        private string selected;
        private string preview = "";
        private string saveName = "";
        private string message = "";
        private Vector2 scroll;

        /// <summary>Vytvoří záložku.</summary>
        /// <param name="defer">Odloží akci tlačítka mimo kreslení (viz ScriptEditorWindow.pending).</param>
        /// <param name="editorText">Vrátí text z editoru.</param>
        /// <param name="insert">Vloží do editoru skript: název, kód.</param>
        /// <param name="canInsert">Smí se teď kód v editoru měnit?</param>
        public ScriptLibraryPanel(System.Action<System.Action> defer, Func<string> editorText,
            System.Action<string, string> insert, Func<bool> canInsert)
        {
            this.defer = defer;
            this.editorText = editorText;
            this.insert = insert;
            this.canInsert = canInsert;
        }

        /// <summary>Načte seznam znovu a předvyplní název pro uložení (otevření záložky, jiné CPU).</summary>
        /// <param name="scriptName">Název skriptu v editoru.</param>
        public void Open(string scriptName)
        {
            saveName = scriptName;
            message = "";
            selected = null;
            Reload();
        }

        /// <summary>Načte seznam skriptů.</summary>
        private void Reload() => Try(() => names = ScriptFiles.LibraryNames());

        /// <summary>Vykreslí záložku.</summary>
        /// <param name="header">Styl nadpisů.</param>
        /// <param name="body">Styl náhledu kódu.</param>
        public void Draw(GUIStyle header, GUIStyle body)
        {
            GUILayout.Label(ModStrings.LibrarySaveHeader, header);
            GUI.SetNextControlName(ScriptEditorWindow.ControlPrefix + "LibraryName");
            saveName = GUILayout.TextField(saveName);
            bool exists = names.Exists(n => string.Equals(n, ScriptFiles.SanitizeName(saveName), StringComparison.OrdinalIgnoreCase));
            if (GUILayout.Button(exists ? ModStrings.LibraryOverwrite : ModStrings.ButtonLibrary))
                defer(Save);
            GUILayout.Label(message);

            GUILayout.Label(ModStrings.LibraryListHeader, header);
            scroll = GUILayout.BeginScrollView(scroll);
            if (names.Count == 0)
                GUILayout.Label(ModStrings.LibraryEmpty);
            foreach (string name in names)
            {
                if (GUILayout.Button(name == selected ? "▶ " + name : name))
                    defer(() => Select(name));
                if (name != selected)
                    continue;
                bool enabled = canInsert();
                GUI.enabled = enabled;
                if (GUILayout.Button(enabled ? ModStrings.LibraryInsert : ModStrings.LibraryInsertLocked))
                    defer(() => insert(name, preview));
                GUI.enabled = true;
                GUILayout.Label(preview, body);
            }
            GUILayout.EndScrollView();
        }

        /// <summary>Rozbalí náhled skriptu, druhé kliknutí ho sbalí.</summary>
        private void Select(string name)
        {
            message = "";
            if (name == selected)
            {
                selected = null;
                return;
            }
            Try(() =>
            {
                preview = ScriptFiles.ReadLibrary(name);
                selected = name;
            });
        }

        /// <summary>Uloží text z editoru do knihovny pod zadaným názvem.</summary>
        private void Save() => Try(() =>
        {
            string name = ScriptFiles.SaveToLibrary(saveName, editorText());
            selected = null;
            names = ScriptFiles.LibraryNames();
            message = string.Format(ModStrings.LibrarySaved, name);
        });

        /// <summary>Provede akci se soubory, chybu ukáže v záložce.</summary>
        private void Try(System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                message = string.Format(ModStrings.LibraryFailed, e.Message);
                Debug.LogWarning($"{PyCpuMod.LogPrefix} Knihovna: {e.Message}");
            }
        }
    }
}
