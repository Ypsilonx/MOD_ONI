using System.Collections.Generic;
using System.Linq;
using BuildAdvisor.Core.Model;

namespace BuildAdvisor.Colony
{
    /// <summary>
    /// Sestaví snímek kolonie z načtené hry: vlastnosti prvků (°C), zásoby aktivního asteroidu,
    /// objevenost a stav budov. Volat jen na hlavním vlákně v načtené hře.
    /// </summary>
    internal static class SnapshotBuilder
    {
        private const float KelvinOffset = 273.15f;

        /// <summary>Sestaví snímek pro zadané budovy.</summary>
        /// <param name="buildingIds">ID budov z návodů.</param>
        public static ColonySnapshot Build(IEnumerable<string> buildingIds)
        {
            // Spaced Out: jen aktivní asteroid (bez spojených světů), tam hráč staví.
            var inventory = ClusterManager.Instance?.activeWorld?.worldInventory;
            var discovered = DiscoveredResources.Instance;

            var elements = ElementLoader.elements
                .Where(e => !e.disabled && !e.IsVacuum && IsDlcActive(e.dlcId))
                .Select(e => ToInfo(e, inventory, discovered))
                .ToList();

            var techItems = Db.Get().TechItems;
            var buildings = new Dictionary<string, BuildingInfo>();
            foreach (var id in buildingIds)
            {
                var def = Assets.GetBuildingDef(id);
                // Neznámá budova, budova z DLC, které save nemá, nebo budova, kterou aktivní DLC zakazuje
                // (např. raketové díly základní hry ve Spaced Out): ve snímku chybí = Unknown.
                if (def == null
                    || !(def.GetRequiredDlcIds() ?? new string[0]).All(IsDlcActive)
                    || (def.GetForbiddenDlcIds() ?? new string[0]).Any(d => !string.IsNullOrEmpty(d) && Game.IsDlcActiveForCurrentSave(d)))
                    continue;
                // Budovy bez položky v tech stromu jsou dostupné od začátku.
                // Pozor: IsTechItemComplete vrací true i pro neznámé ID, proto TryGet.
                var tech = techItems.TryGet(id);
                buildings[id] = new BuildingInfo
                {
                    Name = STRINGS.UI.StripLinkFormatting(def.Name),
                    Status = tech == null || tech.IsComplete() ? BuildingStatus.Available : BuildingStatus.NotResearched,
                };
            }

            return new ColonySnapshot { Elements = elements, Buildings = buildings };
        }

        /// <summary>Převede prvek hry na ElementInfo (°C, název bez značek, tagy kategorií).</summary>
        private static ElementInfo ToInfo(Element e, WorldInventory inventory, DiscoveredResources discovered)
        {
            // Vlastní tag prvku (= jeho ID, např. "ChlorineGas") umožní roli chtít konkrétní prvek.
            var tags = new HashSet<string>(e.oreTags.Select(t => t.Name)) { e.materialCategory.Name, e.tag.Name };
            return new ElementInfo
            {
                Id = e.id.ToString(),
                Name = STRINGS.UI.StripLinkFormatting(e.name),
                Tags = tags,
                State = e.IsSolid ? MaterialState.Solid : e.IsLiquid ? MaterialState.Liquid : MaterialState.Gas,
                Conductivity = e.thermalConductivity,
                HeatCapacity = e.specificHeatCapacity,
                LowTempC = e.lowTemp - KelvinOffset,
                HighTempC = e.highTemp - KelvinOffset,
                // Hra přidává materiálům modifikátor atributu budovy OverheatTemperature (ElementLoader, ocel +200).
                OverheatModC = e.attributeModifiers
                    .Where(m => m.AttributeId == Db.Get().BuildingAttributes.OverheatTemperature.Id && !m.IsMultiplier)
                    .Sum(m => m.Value),
                AvailableKg = inventory != null ? inventory.GetAmount(e.tag, false) : 0f,
                Discovered = discovered != null && discovered.IsDiscovered(e.tag),
            };
        }

        /// <summary>Je obsah s daným DLC ID v aktuálním savu? Prázdné ID = základní hra.</summary>
        private static bool IsDlcActive(string dlcId) =>
            string.IsNullOrEmpty(dlcId) || Game.IsDlcActiveForCurrentSave(dlcId);
    }
}
