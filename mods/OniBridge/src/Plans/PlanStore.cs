using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OniBridge.Plans
{
    /// <summary>
    /// Ukládá zobrazený plán do %LOCALAPPDATA%\OniBridge\plans\&lt;kolonie&gt;.json, mimo save. Ukládá se jen zadání,
    /// stav míst se po načtení vždy znovu zjistí ze hry.
    /// </summary>
    internal static class PlanStore
    {
        /// <summary>Soubor načtené kolonie; GUID zůstává stejný ve všech jejích savech.</summary>
        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OniBridge", "plans",
            SaveLoader.Instance.GameInfo.colonyGuid + ".json");

        /// <summary>Uloží plán, null uložený plán smaže. Chyba zápisu plán ve hře nezruší, jen se zaloguje.</summary>
        public static void Save(BuildPlan plan)
        {
            try
            {
                string file = FilePath;
                if (plan == null)
                {
                    if (File.Exists(file))
                        File.Delete(file);
                    return;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var json = new JObject { ["world"] = plan.WorldId, ["current"] = plan.Current, ["plan"] = plan.Source };
                File.WriteAllText(file, json.ToString(Formatting.Indented));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{OniBridgeMod.LogPrefix} Plán se nepodařilo uložit: {e.Message}");
            }
        }

        /// <summary>Načte uložený plán kolonie, null = žádný není nebo nejde použít (důvod je v logu, soubor zůstane).</summary>
        public static BuildPlan Load()
        {
            string file = FilePath;
            if (!File.Exists(file))
                return null;
            try
            {
                var json = JObject.Parse(File.ReadAllText(file));
                var plan = PlanParser.Parse((JObject)json["plan"], (int)json["world"]);
                plan.Current = Math.Max(0, Math.Min((int)json["current"], plan.Steps.Count - 1));
                return plan;
            }
            catch (Exception e)
            {
                // Typicky starší save, kde místo ještě není odkryté, nebo budova z vypnutého modu.
                Debug.LogWarning($"{OniBridgeMod.LogPrefix} Uložený plán nejde načíst: {e.Message}");
                return null;
            }
        }
    }
}
