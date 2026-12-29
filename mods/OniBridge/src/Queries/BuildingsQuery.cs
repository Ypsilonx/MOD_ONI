using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Nástroje list_buildings (co kde stojí a v jakém je stavu) a building_info (vlastnosti typu budovy).</summary>
    internal static class BuildingsQuery
    {
        private const int DefaultLimit = 100;
        private const int MaxLimit = 300;
        private const float KelvinOffset = 273.15f;

        /// <summary>list_buildings: odkryté budovy aktivního asteroidu. Dlaždice, žebříky, potrubí a kulisy ruin jen na výslovný filtr.</summary>
        /// <param name="args">filter (část ID nebo názvu), region {x, y, w, h}, limit; vše nepovinné.</param>
        public static object List(JObject args)
        {
            ColonyGuard.Require();
            int world = ClusterManager.Instance.activeWorldId;
            string filter = Args.OptionalText(args, "filter");
            int limit = Math.Max(1, Math.Min(MaxLimit, Args.OptionalInt(args, "limit") ?? DefaultLimit));
            var region = args["region"] is JObject r ? Region.Parse(r) : (Region?)null;

            var found = Components.BuildingCompletes.Items
                .Where(b => PlacementRules.IsCellVisible(b.GetCell(), world))
                .Where(b => filter == null ? !b.Def.IsTilePiece && !b.Def.isUtility && !IsRuinDecoration(b.Def) : Matches(b.Def, filter))
                .Select(b => (building: b, at: Grid.CellToXY(b.GetCell())))
                .Where(b => region == null || region.Value.Contains(b.at.x, b.at.y))
                .OrderBy(b => b.building.Def.PrefabID).ThenBy(b => b.at.x).ThenBy(b => b.at.y)
                .ToList();
            return new { total = found.Count, buildings = found.Take(limit).Select(b => Describe(b.building, b.at)).ToList() };
        }

        /// <summary>Kulisy ruin (zdi a okna Gravitas): jsou jich desítky a vytlačily by ze seznamu skutečné budovy.</summary>
        private static bool IsRuinDecoration(BuildingDef def) => def.PrefabID.StartsWith("Prop", StringComparison.Ordinal);

        private static bool Matches(BuildingDef def, string filter) =>
            def.PrefabID.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
            || Names.Clean(def.Name).IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private static object Describe(BuildingComplete building, Vector2I at)
        {
            var element = building.GetComponent<PrimaryElement>();
            var operational = building.GetComponent<Operational>();
            return new
            {
                id = building.Def.PrefabID,
                name = Names.Clean(building.GetProperName()),
                at.x,
                at.y,
                orientation = building.Orientation.ToString(),
                // Umyvadla: směr chůze, při kterém se použijí. null = budova směr nemá.
                used_when_walking = building.GetComponent<DirectionControl>()?.allowedDirection.ToString(),
                material = element == null ? null : Names.Clean(element.Element.name),
                temperature_c = element == null ? (double?)null : Math.Round(element.Temperature - KelvinOffset, 1),
                // null = budova žádný provozní stav nemá (postel, skříň…).
                operational = operational?.IsOperational,
                active = operational?.IsActive,
                status = StatusTexts(building.GetComponent<KSelectable>()),
            };
        }

        /// <summary>Stavové hlášky, které hra u budovy ukazuje. Skupina má jen GetEnumerator, LINQ na ní nefunguje.</summary>
        private static List<string> StatusTexts(KSelectable selectable)
        {
            var texts = new List<string>();
            var group = selectable == null ? null : selectable.GetStatusItemGroup();
            if (group != null)
                foreach (var entry in group)
                    texts.Add(Names.Clean(entry.GetName()));
            return texts;
        }

        /// <summary>building_info: rozměry, porty, spotřeba, materiály a pravidla umístění.</summary>
        /// <param name="args">building_id.</param>
        public static object Info(JObject args)
        {
            ColonyGuard.Require();
            var def = PlacementRules.FindDef(Args.Text(args, "building_id"));
            // Plocha od kotevního políčka v základní orientaci.
            int left = def.PlacementOffsets.Min(o => o.x), bottom = def.PlacementOffsets.Min(o => o.y);
            return new
            {
                id = def.PrefabID,
                name = Names.Clean(def.Name),
                effect = Names.Clean(def.Effect),
                researched = PlacementRules.IsResearched(def),
                width = def.WidthInCells,
                height = def.HeightInCells,
                area_from_anchor = new { left, bottom, right = def.PlacementOffsets.Max(o => o.x), top = def.PlacementOffsets.Max(o => o.y) },
                placement = def.BuildLocationRule.ToString(),
                rotations = def.PermittedRotations.ToString(),
                // Hmotnosti odpovídají kategoriím ve stejném pořadí; „A&B“ = stačí kterákoli z nich.
                materials = def.MaterialCategory.Select((category, i) => new { category, kg = def.Mass[i] }).ToList(),
                power_use_w = def.EnergyConsumptionWhenActive,
                power_output_w = def.GeneratorWattageRating,
                heat_kdtu_s = def.ExhaustKilowattsWhenActive + def.SelfHeatKilowattsWhenActive,
                overheat_c = def.Overheatable ? Math.Round(def.OverheatTemperature - KelvinOffset) : (double?)null,
                floods = def.Floodable,
                // Porty jako posun od kotevního políčka v základní orientaci.
                power_input = def.RequiresPowerInput ? Offset(def.PowerInputOffset) : null,
                power_output = def.RequiresPowerOutput ? Offset(def.PowerOutputOffset) : null,
                pipe_input = def.InputConduitType == ConduitType.None ? null
                    : new { type = def.InputConduitType.ToString(), at = Offset(def.UtilityInputOffset) },
                pipe_output = def.OutputConduitType == ConduitType.None ? null
                    : new { type = def.OutputConduitType.ToString(), at = Offset(def.UtilityOutputOffset) },
                automation_inputs = def.LogicInputPorts?.Select(p => Offset(p.cellOffset)).ToList(),
                automation_outputs = def.LogicOutputPorts?.Select(p => Offset(p.cellOffset)).ToList(),
            };
        }

        private static object Offset(CellOffset offset) => new { dx = offset.x, dy = offset.y };
    }
}
