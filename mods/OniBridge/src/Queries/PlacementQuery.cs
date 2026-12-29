using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Nástroj check_placement: jde budovu na daném místě postavit podle pravidel hry?</summary>
    internal static class PlacementQuery
    {
        /// <summary>Ověří místo na aktivním asteroidu. Nic nestaví, zásoby nekontroluje.</summary>
        /// <param name="args">building_id, x, y, orientation (Neutral, R90, R180, R270, FlipH, FlipV).</param>
        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            var def = PlacementRules.FindDef(Args.Text(args, "building_id"));
            int x = Args.Int(args, "x"), y = Args.Int(args, "y");
            var orientation = PlacementRules.ParseOrientation(Args.Text(args, "orientation"), def);
            int cell = PlacementRules.ToCell(x, y);

            bool canBuild = false, replaces = false;
            string reason;
            if (!PlacementRules.IsAreaVisible(def, cell, orientation, ClusterManager.Instance.activeWorldId))
                reason = "Neodkryté políčko nebo místo mimo aktivní asteroid.";
            else
                canBuild = PlacementRules.Check(def, cell, orientation, out replaces, out reason);

            return new
            {
                building_id = def.PrefabID,
                name = STRINGS.UI.StripLinkFormatting(def.Name),
                x,
                y,
                width = def.WidthInCells,
                height = def.HeightInCells,
                orientation = orientation.ToString(),
                can_build = canBuild,
                replaces_existing = replaces,
                reason = canBuild || reason == null ? null : STRINGS.UI.StripLinkFormatting(reason),
                researched = PlacementRules.IsResearched(def),
            };
        }
    }
}
