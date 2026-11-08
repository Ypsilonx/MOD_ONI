using System;
using System.Collections.Generic;
using System.Linq;
using YamlDotNet.Serialization;

namespace BuildAdvisor.Spike
{
    /// <summary>
    /// Spike (task 1): ověří, že z načtené hry přečteme vše, co rádce potřebuje (vlastnosti prvků,
    /// zásoby, objevenost, výzkum a materiály budov, YAML). Dočasné – nahradí SnapshotBuilder v tasku 4.
    /// </summary>
    internal static class SpikeDump
    {
        private const float KelvinOffset = 273.15f;

        private static readonly SimHashes[] SampleElements = { SimHashes.Water, SimHashes.Ceramic, SimHashes.Copper };

        // Poslední ID záměrně neexistuje: ověřuje, co hra vrací pro neznámou budovu.
        private static readonly string[] SampleBuildings = { "LiquidConditioner", "SteamTurbine2", "BA_NoSuchBuilding" };

        /// <summary>
        /// Malá struktura návodu pro ověření YamlDotNet ze hry. Vlastnosti, ne pole: YamlDotNet ve hře
        /// veřejná pole neplní (ověřeno mimo hru, „Property 'name' not found“).
        /// </summary>
        public class SpikeRecipe
        {
            public string name { get; set; }
            public List<string> pitfalls { get; set; }
        }

        /// <summary>Vypíše stav kolonie do Player.log. Chyba se jen zaloguje, hru neshodí.</summary>
        /// <param name="trigger">Co výpis spustilo (načtení hry / zkratka).</param>
        public static void Run(string trigger)
        {
            Log($"--- výpis ({trigger}) ---");
            Try("prvky", DumpElements);
            Try("budovy", DumpBuildings);
            Try("yaml", DumpYaml);
        }

        /// <summary>Počty prvků a vlastnosti vzorových prvků včetně zásob a objevenosti.</summary>
        private static void DumpElements()
        {
            var all = ElementLoader.elements;
            Log($"prvky: celkem {all.Count}, aktivních {all.Count(e => !e.disabled)}");

            var inventory = ClusterManager.Instance?.activeWorld?.worldInventory;
            foreach (var hash in SampleElements)
            {
                var e = ElementLoader.FindElementByHash(hash);
                float kg = inventory != null ? inventory.GetAmount(e.tag, false) : -1f;
                bool discovered = DiscoveredResources.Instance != null && DiscoveredResources.Instance.IsDiscovered(e.tag);
                Log($"prvek {e.id} '{e.name}': stav={e.state} k={e.thermalConductivity} shc={e.specificHeatCapacity} "
                    + $"low={e.lowTemp - KelvinOffset:F1}°C high={e.highTemp - KelvinOffset:F1}°C "
                    + $"kategorie={e.materialCategory} oreTags=[{string.Join(",", e.oreTags.Select(t => t.Name))}] "
                    + $"objeveno={discovered} zásoba={kg:F0} kg");
            }
        }

        /// <summary>Existence, výzkum a požadované materiály vzorových budov.</summary>
        private static void DumpBuildings()
        {
            var techItems = Db.Get().TechItems;
            foreach (var id in SampleBuildings)
            {
                var def = Assets.GetBuildingDef(id);
                string materials = def == null ? "-" : string.Join(" | ",
                    def.MaterialCategory.Select((cat, i) => $"{cat} {def.Mass[i]} kg"));
                string dlc = def == null ? "-" : string.Join(",", def.GetRequiredDlcIds() ?? new string[0]);
                Log($"budova {id}: def={def != null} techItem={techItems.TryGet(id) != null} "
                    + $"vyzkoumáno={techItems.IsTechItemComplete(id)} materiály=[{materials}] dlc=[{dlc}]");
            }
        }

        /// <summary>Deserializace malého YAML přes YamlDotNet zabudovaný ve hře (Assembly-CSharp-firstpass).</summary>
        private static void DumpYaml()
        {
            const string yaml = "name: Parní místnost\npitfalls:\n  - turbína nad 125 °C\n  - izolace\n";
            var recipe = new DeserializerBuilder().Build().Deserialize<SpikeRecipe>(yaml);
            Log($"yaml: name='{recipe.name}' pitfalls={recipe.pitfalls.Count} ('{recipe.pitfalls[0]}')");
        }

        /// <summary>Spustí část výpisu; výjimku zaloguje, aby spike nikdy neshodil hru.</summary>
        private static void Try(string part, System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{BuildAdvisorMod.LogPrefix} spike {part} selhal: {ex}");
            }
        }

        /// <summary>Zapíše řádek s prefixem modu do Player.log.</summary>
        private static void Log(string message) => Debug.Log($"{BuildAdvisorMod.LogPrefix} {message}");
    }
}
