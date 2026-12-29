using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Nástroj game_status: co je načtené, cyklus, pauza, asteroidy a pozice tiskárny.</summary>
    internal static class StatusQuery
    {
        /// <summary>Vrátí stav hry; funguje i v hlavním menu.</summary>
        public static object Run(JObject args)
        {
            // KleiVersion.ChangeList je const: přímý odkaz by zapekl číslo z doby buildu modu.
            object build = typeof(KleiVersion).GetField("ChangeList").GetValue(null);
            string mod = typeof(StatusQuery).Assembly.GetName().Version.ToString(3);
            if (!ColonyGuard.IsLoaded)
                return new { colony_loaded = false, game_build = build, mod_version = mod };

            var speed = SpeedControlScreen.Instance;
            int active = ClusterManager.Instance.activeWorldId;
            return new
            {
                colony_loaded = true,
                game_build = build,
                mod_version = mod,
                colony = SaveGame.Instance.BaseName,
                // Hra na obrazovce ukazuje cyklus od 1.
                cycle = GameClock.Instance.GetCycle() + 1,
                cycle_percent = (int)(GameClock.Instance.GetCurrentCycleAsPercentage() * 100f),
                paused = speed != null && speed.IsPaused,
                // Vnitřky raket jsou také světy; tady jen objevené asteroidy.
                asteroids = ClusterManager.Instance.WorldContainers
                    .Where(w => w.IsDiscovered && !w.IsModuleInterior)
                    .Select(w => new
                    {
                        id = w.id,
                        name = STRINGS.UI.StripLinkFormatting(w.GetProperName()),
                        active = w.id == active,
                        x = w.WorldOffset.x,
                        y = w.WorldOffset.y,
                        width = w.WorldSize.x,
                        height = w.WorldSize.y,
                    })
                    .ToList(),
                // Výchozí bod pro orientaci na mapě.
                printing_pods = Components.Telepads.Items
                    .Select(t => Grid.CellToXY(Grid.PosToCell(t)))
                    .Select(p => new { p.x, p.y })
                    .ToList(),
            };
        }
    }
}
