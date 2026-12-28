using System.Collections.Generic;
using UnityEngine;

namespace PyCPU
{
    /// <summary>
    /// Pravý sloupec editoru: stav, chyba, živé IN/OUT s ručním zadáním vstupů, log a storage. Texty se skládají v <see cref="Refresh"/>
    /// několikrát za sekundu, ne při každém kreslení, a jen když je okno otevřené.
    /// </summary>
    internal sealed class ScriptInfoPanel
    {
        /// <summary>Jak často (s) obnovovat hodnoty a storage (převod storage je dražší).</summary>
        private const float RefreshInterval = 0.2f;
        private const float StorageInterval = 1f;

        /// <summary>Delší storage se ve výpisu ořízne.</summary>
        private const int MaxStorageChars = 3000;

        /// <summary>Začátek jmen políček s ručními vstupy (podle nich okno pozná, že se píše).</summary>
        public const string FieldPrefix = "PyCpuIn";

        /// <summary>Šířka políčka ručního vstupu.</summary>
        private const float FieldWidth = 80f;

        private static readonly Color HeaderColor = new Color(0.55f, 0.75f, 0.95f);
        private static readonly Color ErrorColor = new Color(1f, 0.5f, 0.5f);

        /// <summary>Dvojice nadpis a obsah v pořadí zobrazení.</summary>
        private readonly List<KeyValuePair<string, string>> sections = new List<KeyValuePair<string, string>>();

        /// <summary>Živé hodnoty vstupů a texty políček s ručními hodnotami.</summary>
        private readonly string[] inputLines = new string[PyCpuConfig.PinCount];
        private readonly string[] fields = new string[PyCpuConfig.PinCount];

        private float nextRefresh;
        private float nextStorage;
        private string storage = "";
        private Vector2 scroll;
        private GUIStyle header;
        private GUIStyle body;
        private GUIStyle error;

        /// <summary>Vrátí CPU skutečné vstupy a vyprázdní políčka (zavření okna, jiné CPU).</summary>
        /// <param name="cpu">CPU, které se přestává upravovat; může být už zbourané.</param>
        public void ClearManualInputs(PyCpu cpu)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = "";
                if (cpu != null)
                    cpu.SetManualInput(i, null);
            }
        }

        /// <summary>Při dalším Refresh přečte vše hned (jiné CPU, uložení).</summary>
        public void Invalidate() => nextRefresh = nextStorage = 0;

        /// <summary>Podle potřeby znovu složí texty. Volat z Update: v OnGUI by se změnil počet prvků uprostřed snímku.</summary>
        public void Refresh(PyCpu cpu)
        {
            float now = Time.unscaledTime; // běží i při pauze hry
            if (now < nextRefresh)
                return;
            nextRefresh = now + RefreshInterval;
            // Při krokování chce hráč výsledek vidět hned.
            if (now >= nextStorage || cpu.State == PyCpuState.Paused)
            {
                nextStorage = now + StorageInterval;
                storage = cpu.DescribeStorage();
                if (storage.Length > MaxStorageChars)
                    storage = storage.Substring(0, MaxStorageChars) + "\n…";
            }

            sections.Clear();
            Add(ModStrings.EditorState, PyCpuStatusItems.StatusText(cpu) + "\n" + string.Format(ModStrings.EditorTick, cpu.TickCount));
            if (cpu.Error != null)
                Add(ModStrings.StateError, cpu.Error);
            for (int i = 0; i < inputLines.Length; i++)
                inputLines[i] = PyCpuStatusItems.PinText("IN", i, cpu.Inputs[i]);
            Add(ModStrings.EditorOutputs, PyCpuStatusItems.PinsTooltip("OUT", cpu.GetOutput));
            string[] logs = cpu.Logs;
            Add(ModStrings.LogHeader, logs.Length == 0 ? ModStrings.LogEmpty : string.Join("\n", logs));
            Add(ModStrings.EditorStorage, storage);
        }

        /// <summary>Přidá sekci.</summary>
        private void Add(string title, string text) => sections.Add(new KeyValuePair<string, string>(title, text));

        /// <summary>Vykreslí sloupec.</summary>
        /// <param name="cpu">Upravované CPU (ruční vstupy).</param>
        /// <param name="width">Šířka sloupce v pixelech.</param>
        /// <param name="font">Neproporcionální písmo editoru.</param>
        public void Draw(PyCpu cpu, float width, Font font)
        {
            EnsureStyles(font);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Width(width));
            DrawInputs(cpu);
            foreach (KeyValuePair<string, string> section in sections)
            {
                GUILayout.Label(section.Key, header);
                GUILayout.Label(section.Value, section.Key == ModStrings.StateError ? error : body);
            }
            GUILayout.EndScrollView();
        }

        /// <summary>Vstupy: živá hodnota a políčko, kterým ji jde pro zkoušku přepsat.</summary>
        private void DrawInputs(PyCpu cpu)
        {
            GUILayout.Label(ModStrings.EditorInputs, header);
            for (int i = 0; i < fields.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(inputLines[i], body);
                bool valid = PinValue.TryParse(fields[i], out int? value);
                cpu.SetManualInput(i, value);
                Color original = GUI.backgroundColor;
                if (!valid)
                    GUI.backgroundColor = ErrorColor;
                GUI.SetNextControlName(FieldPrefix + i);
                fields[i] = GUILayout.TextField(fields[i], GUILayout.Width(FieldWidth));
                GUI.backgroundColor = original;
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>Vytvoří styly (jen uvnitř OnGUI). Bez richText: log a chyby můžou obsahovat znaky &lt; a &gt;.</summary>
        private void EnsureStyles(Font font)
        {
            if (header != null)
                return;
            header = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, richText = false };
            header.normal.textColor = HeaderColor;
            body = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13, wordWrap = true, richText = false };
            error = new GUIStyle(body);
            error.normal.textColor = ErrorColor;
        }
    }
}
