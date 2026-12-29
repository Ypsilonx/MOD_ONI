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
        private const string Kind = "plans";

        /// <summary>Uloží plán, null uložený plán smaže. Chyba zápisu plán ve hře nezruší, jen se zaloguje.</summary>
        public static void Save(BuildPlan plan)
        {
            var json = plan == null ? null
                : new JObject { ["world"] = plan.WorldId, ["current"] = plan.Current, ["plan"] = plan.Source };
            ColonyFile.Write(Kind, json?.ToString(Formatting.Indented));
        }

        /// <summary>Načte uložený plán kolonie, null = žádný není nebo nejde použít (důvod je v logu, soubor zůstane).</summary>
        public static BuildPlan Load()
        {
            string file = ColonyFile.Path(Kind);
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
