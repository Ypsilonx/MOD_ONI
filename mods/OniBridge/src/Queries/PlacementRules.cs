using System;
using UnityEngine;

namespace OniBridge.Queries
{
    /// <summary>Pravidla hry pro umístění budovy; sdílí je check_placement a plán stavby.</summary>
    internal static class PlacementRules
    {
        /// <summary>Převede otočení a ověří, že ho budova umí.</summary>
        public static Orientation ParseOrientation(string text, BuildingDef def)
        {
            if (!Enum.TryParse(text, out Orientation o) || !Enum.IsDefined(typeof(Orientation), o) || o == Orientation.NumRotations)
                throw new BridgeException($"Neznámé otočení '{text}'.");
            bool allowed = o == Orientation.Neutral
                || (def.PermittedRotations == PermittedRotations.R90 && o == Orientation.R90)
                || (def.PermittedRotations == PermittedRotations.R360 && o <= Orientation.R270)
                || (def.PermittedRotations == PermittedRotations.FlipH && o == Orientation.FlipH)
                || (def.PermittedRotations == PermittedRotations.FlipV && o == Orientation.FlipV);
            if (!allowed)
                throw new BridgeException($"Budova {def.PrefabID} otočení {o} neumí (povolené: {def.PermittedRotations}).");
            return o;
        }

        /// <summary>Najde budovu podle ID.</summary>
        public static BuildingDef FindDef(string id)
        {
            var def = Assets.GetBuildingDef(id);
            return def != null ? def : throw new BridgeException($"Neznámá budova '{id}'.");
        }

        /// <summary>Převede souřadnice na políčko, mimo mapu vyhodí chybu.</summary>
        public static int ToCell(int x, int y) =>
            x >= 0 && y >= 0 && x < Grid.WidthInCells && y < Grid.HeightInCells
                ? Grid.XYToCell(x, y)
                : throw new BridgeException($"Políčko {x},{y} je mimo mapu ({Grid.WidthInCells}×{Grid.HeightInCells}).");

        /// <summary>Je budova vyzkoumaná? Bez položky v tech stromu je dostupná od začátku.</summary>
        public static bool IsResearched(BuildingDef def)
        {
            // IsTechItemComplete vrací true i pro neznámé ID, proto TryGet.
            var tech = Db.Get().TechItems.TryGet(def.PrefabID);
            return tech == null || tech.IsComplete();
        }

        /// <summary>Je políčko odkryté a na daném asteroidu?</summary>
        public static bool IsCellVisible(int cell, int world) =>
            Grid.IsValidCell(cell) && Grid.IsVisible(cell) && Grid.WorldIdx[cell] == world;

        /// <summary>Jsou odkrytá všechna políčka budovy? Jinak by odpověď prozrazovala mapu.</summary>
        public static bool IsAreaVisible(BuildingDef def, int cell, Orientation orientation, int world)
        {
            bool visible = true;
            def.RunOnArea(cell, orientation, c => visible &= IsCellVisible(c, world));
            return visible;
        }

        /// <summary>Zeptá se pravidel hry, nejdřív na volné místo, pak na nahrazení stávající dlaždice.</summary>
        public static bool Check(BuildingDef def, int cell, Orientation orientation, out bool replaces, out string reason)
        {
            replaces = false;
            // Hra chce náhled stavby na daném místě (čte z něj porty automatizace). Prefab nestačí: port by se
            // zaregistroval na jeho pozici a zůstal by tam. Dočasný náhled se zničí dřív, než se snímek vykreslí.
            var preview = GameUtil.KInstantiate(def.BuildingPreview, Grid.CellToPosCBC(cell, def.SceneLayer),
                Grid.SceneLayer.Ore, null, LayerMask.NameToLayer("Place"));
            try
            {
                preview.GetComponent<Rotatable>()?.SetOrientation(orientation);
                preview.SetActive(true);
                if (def.IsValidBuildLocation(preview, cell, orientation, false, out reason)
                    && def.IsValidPlaceLocation(preview, cell, orientation, false, out reason, true))
                    return true;

                if (!CanReplace(def, cell, orientation))
                    return false;
                replaces = def.IsValidBuildLocation(preview, cell, orientation, true, out string replaceReason)
                    && def.IsValidPlaceLocation(preview, cell, orientation, true, out replaceReason, true);
                reason = replaces ? null : replaceReason;
                return replaces;
            }
            finally
            {
                UnityEngine.Object.Destroy(preview);
            }
        }

        /// <summary>
        /// Je důvod zamítnutí překážka, která sama nezmizí? Ostatní důvody (chybí podlaha, zeď…) může vyřešit
        /// dřívější krok plánu.
        /// </summary>
        /// <param name="reason">Text důvodu přímo od hry, bez úprav.</param>
        public static bool IsObstruction(string reason) =>
            reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_BURIEDOBJECT
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_IMPENETRABLE
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_LIQUID_CONDUIT_FORBIDDEN
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_NOT_IN_TILES
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_GASPORTS_OVERLAP
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_LIQUIDPORTS_OVERLAP
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_SOLIDPORTS_OVERLAP
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_LOGIC_PORTS_OBSTRUCTED
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_WIRECONNECTORS_OVERLAP
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_HIGHWATT_NOT_IN_TILE
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_WIRE_OBSTRUCTION
            || reason == STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_BACK_WALL;

        /// <summary>Název věci, která v ploše budovy zabírá její vrstvu; null = nic takového (např. překryv portů).</summary>
        public static string FindObstacle(BuildingDef def, int cell, Orientation orientation)
        {
            string name = null;
            def.RunOnArea(cell, orientation, c =>
            {
                foreach (var layer in new[] { def.ObjectLayer, def.TileLayer })
                {
                    var go = name != null || layer == ObjectLayer.NumLayers ? null : Grid.Objects[c, (int)layer];
                    if (go != null && go.GetComponent<BuildingPreview>() == null)
                        name = STRINGS.UI.StripLinkFormatting(go.GetProperName());
                }
            });
            return name;
        }

        /// <summary>Stojí tu něco, co hra dovolí touto budovou nahradit? Stejné podmínky jako BuildTool.TryBuild.</summary>
        private static bool CanReplace(BuildingDef def, int cell, Orientation orientation)
        {
            if (def.ReplacementLayer == ObjectLayer.NumLayers)
                return false;
            bool occupied = false;
            def.RunOnArea(cell, orientation, c => occupied |= def.IsReplacementLayerOccupied(c));
            var candidate = def.GetReplacementCandidate(cell);
            var existing = candidate == null ? null : candidate.GetComponent<BuildingComplete>();
            return !occupied && existing != null && existing.Def.Replaceable && existing.Def != def && def.CanReplace(candidate);
        }
    }
}
