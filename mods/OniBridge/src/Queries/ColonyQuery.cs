using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Nástroj colony_overview: jídlo, zásoby, budovy, diagnostika a upozornění aktivního asteroidu.</summary>
    internal static class ColonyQuery
    {
        /// <summary>Kolik nejpočetnějších surovin vrátit.</summary>
        private const int MaxMaterials = 40;

        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            var world = ClusterManager.Instance.activeWorld;
            return new
            {
                cycle = GameClock.Instance.GetCycle() + 1,
                // Hra zásoby po načtení dopočítává postupně; do té doby jsou jídlo a suroviny neúplné.
                inventory_ready = world.worldInventory.HasValidCount,
                fast_workers = Game.Instance.FastWorkersModeActive,
                game_settings = CustomGameSettings.Instance.QualitySettings.Keys
                    .ToDictionary(id => id, id => CustomGameSettings.Instance.GetCurrentQualitySetting(id)?.id),
                asteroid = Names.Clean(world.GetProperName()),
                duplicants = Components.LiveMinionIdentities.Items.Count(m => m.GetMyWorldId() == world.id),
                printing_pod_ready = Immigration.Instance != null && Immigration.Instance.ImmigrantsAvailable,
                food = Food(world.worldInventory),
                materials_kg = Materials(world.worldInventory),
                buildings = Components.BuildingCompletes.Items
                    .Where(b => PlacementRules.IsCellVisible(b.GetCell(), world.id)) // neodkryté ruiny neprozrazovat
                    .GroupBy(b => b.Def)
                    .OrderByDescending(g => g.Count())
                    .Select(g => new { id = g.Key.PrefabID, name = Names.Clean(g.Key.Name), count = g.Count() })
                    .ToList(),
                diagnostics = Diagnostics(world.id),
                notifications = Notifications(),
            };
        }

        /// <summary>Jídlo ve skladech a volně ležící; hra počítá v kaloriích, zobrazuje kcal.</summary>
        private static object Food(WorldInventory inventory)
        {
            var units = new Dictionary<string, float>();
            float calories = RationTracker.Get().CountAmount(units, inventory);
            return new
            {
                total_kcal = (int)(calories / 1000f),
                eaten_yesterday_kcal = (int)(RationTracker.Get().previousFrame.amountConsumed / 1000f),
                items = units.Select(u => new { name = Names.Clean(TagManager.GetProperName(u.Key)), units = System.Math.Round(u.Value, 1) }).ToList(),
            };
        }

        /// <summary>Dosažitelné suroviny ve skladech a na zemi. Kapaliny a plyny v místnostech a trubkách sem hra nepočítá.</summary>
        private static object Materials(WorldInventory inventory) =>
            inventory.GetAccessibleAmounts()
                .Select(a => (element: ElementLoader.GetElement(a.Key), kg: a.Value))
                .Where(a => a.element != null && a.kg >= 1f)
                .OrderByDescending(a => a.kg)
                .Take(MaxMaterials)
                .Select(a => new { id = a.element.id.ToString(), name = Names.Clean(a.element.name), kg = (int)a.kg })
                .ToList();

        /// <summary>Vlastní hodnocení hry („dost postelí“, „málo jídla“…), jen to, k čemu má data.</summary>
        private static object Diagnostics(int world)
        {
            var utility = ColonyDiagnosticUtility.Instance;
            if (utility == null || !utility.diagnosticDisplaySettings.TryGetValue(world, out var known))
                return new object[0];
            return known.Keys
                .Select(id => utility.GetDiagnostic(id, world))
                .Where(d => d != null && d.LatestResult.opinion != ColonyDiagnostic.DiagnosticResult.Opinion.Unset)
                .OrderBy(d => d.LatestResult.opinion)
                .Select(d => new { id = d.id, name = Names.Clean(d.name), opinion = d.LatestResult.opinion.ToString(), message = Names.Clean(d.LatestResult.Message) })
                .ToList();
        }

        /// <summary>Upozornění v levém horním rohu hry, stejná seskupená s počtem.</summary>
        private static object Notifications()
        {
            // Seznam je privátní; když ho nová verze hry přejmenuje, vrátí se null místo pádu celého přehledu.
            var list = Traverse.Create(NotificationManager.Instance).Field("notifications").GetValue<List<Notification>>();
            return list?.GroupBy(n => (title: Names.Clean(n.titleText), n.Type))
                .Select(g => new { title = g.Key.title, type = g.Key.Type.ToString(), count = g.Count() })
                .ToList();
        }
    }
}
