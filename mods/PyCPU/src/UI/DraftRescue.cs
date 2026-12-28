using System;
using System.IO;
using UnityEngine;

namespace PyCPU
{
    /// <summary>
    /// Záchrana rozepsaného skriptu: neuložený text průběžně ukládá do <c>pycpu\_rozepsane\</c>, aby ho nesmazalo
    /// ukončení hry, načtení savu ani pád. Po uložení nebo zahození změn soubor smaže. Jedna instance na skript v editoru.
    /// </summary>
    internal sealed class DraftRescue
    {
        /// <summary>Podsložka ve složce skriptů kolonie.</summary>
        private const string FolderName = "_rozepsane";

        /// <summary>Jak často (s) nejvýš zapisovat při psaní.</summary>
        private const float WriteInterval = 10f;

        private string writtenPath;
        private string writtenText;
        private float nextWrite;

        /// <summary>Po chybě zkusit znovu až v tomto čase, jinak by se opakovala každý snímek.</summary>
        private float retryAt;

        /// <summary>Vrátí do editoru text zachráněný minule.</summary>
        /// <param name="scriptPath">Soubor skriptu.</param>
        /// <param name="draft">Právě otevřený skript.</param>
        /// <returns>True, když se text v editoru změnil.</returns>
        public bool Restore(string scriptPath, ScriptDraft draft)
        {
            if (scriptPath == null)
                return false;
            try
            {
                string path = PathFor(scriptPath);
                if (!File.Exists(path))
                    return false;
                string text = File.ReadAllText(path);
                writtenPath = path;
                writtenText = text;
                if (text == draft.Text)
                    return false;
                // Skript se od záchrany změnil jinde: nepřepsat ho potichu, ale nechat hráče vybrat.
                bool changed = File.GetLastWriteTimeUtc(scriptPath) > File.GetLastWriteTimeUtc(path);
                draft.Restore(text, changed);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{PyCpuMod.LogPrefix} Rozepsaný skript nejde obnovit: {e.Message}");
                return false;
            }
        }

        /// <summary>Podle stavu editoru zapíše nebo smaže záchranný soubor. Levné, volá se každý snímek.</summary>
        /// <param name="scriptPath">Soubor skriptu, null = CPU už soubor nemá.</param>
        /// <param name="draft">Text v editoru.</param>
        /// <param name="now">True = nečekat na interval (zavření okna, jiné CPU).</param>
        public void Update(string scriptPath, ScriptDraft draft, bool now)
        {
            if (scriptPath == null || (!draft.IsDirty && writtenPath == null))
                return;
            if (!now && (Time.unscaledTime < retryAt || (draft.IsDirty && Time.unscaledTime < nextWrite)))
                return;
            try
            {
                string path = PathFor(scriptPath);
                if (draft.IsDirty && path == writtenPath && draft.Text == writtenText)
                    return;
                nextWrite = Time.unscaledTime + WriteInterval;
                if (writtenPath != null && (!draft.IsDirty || path != writtenPath))
                {
                    File.Delete(writtenPath);
                    writtenPath = null;
                }
                if (!draft.IsDirty)
                    return;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, draft.Text, ScriptFiles.Utf8);
                // Nerozhodnutý konflikt musí přežít i ukončení hry: starší záchrana než skript = Restore se zeptá znovu.
                if (draft.External != null)
                    File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(scriptPath).AddMinutes(-1));
                writtenPath = path;
                writtenText = draft.Text;
            }
            catch (Exception e)
            {
                // Nejspíš přechodný zámek (OneDrive); zkusí se to při dalším intervalu.
                retryAt = Time.unscaledTime + WriteInterval;
                Debug.LogWarning($"{PyCpuMod.LogPrefix} Rozepsaný skript nejde zálohovat: {e.Message}");
            }
        }

        /// <summary>Záchranný soubor pro daný skript.</summary>
        private static string PathFor(string scriptPath) =>
            Path.Combine(Path.GetDirectoryName(scriptPath), FolderName, Path.GetFileName(scriptPath));
    }
}
