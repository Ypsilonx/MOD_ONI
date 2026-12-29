using System.Collections.Generic;
using System.Linq;
using OniBridge.Queries;

namespace OniBridge.Plans
{
    /// <summary>Průběžně porovnává plán s tím, co ve hře opravdu stojí. Volat z hlavního vlákna.</summary>
    internal sealed class PlanTracker
    {
        /// <summary>Jak často (s) zjišťovat, co už je zadané a postavené.</summary>
        private const float BuiltInterval = 0.5f;
        /// <summary>Jak často (s) ověřit pravidly hry jedno další místo (vytváří dočasný náhled).</summary>
        private const float RulesInterval = 0.1f;

        private readonly BuildPlan plan;
        private float nextBuilt;
        private float nextRules;
        private int currentIndex;
        private int otherIndex;
        private bool otherTurn;

        /// <summary>Založí sledování a hned vyhodnotí všechna místa.</summary>
        public PlanTracker(BuildPlan plan)
        {
            this.plan = plan;
            foreach (var item in plan.Steps.SelectMany(s => s.Items))
                foreach (var spot in item.Spots)
                    if (!UpdateBuilt(item, spot))
                        UpdateRules(item, spot);
        }

        /// <summary>Obnoví část stavu; volá se každý snímek.</summary>
        /// <param name="now">Reálný čas v sekundách (běží i při pauze hry).</param>
        public void Tick(float now)
        {
            if (now >= nextBuilt)
            {
                nextBuilt = now + BuiltInterval;
                foreach (var item in plan.Steps.SelectMany(s => s.Items))
                    foreach (var spot in item.Spots)
                        UpdateBuilt(item, spot);
            }
            if (now >= nextRules)
            {
                nextRules = now + RulesInterval;
                // Střídat aktuální krok a ostatní: aktuální má být svěží, kolize se ale musí ukázat v celém plánu.
                otherTurn = !otherTurn;
                if (otherTurn)
                    CheckNext(plan.Steps.Where(s => s != plan.CurrentStep), ref otherIndex);
                else
                    CheckNext(new[] { plan.CurrentStep }, ref currentIndex);
            }
        }

        /// <summary>Ověří pravidly hry další nepostavené místo z daných kroků.</summary>
        private static void CheckNext(IEnumerable<PlanStep> steps, ref int index)
        {
            var open = steps.SelectMany(s => s.Items)
                .Where(i => i.Action == ItemAction.Build)
                .SelectMany(i => i.Spots.Where(s => s.State < ItemState.Ordered).Select(s => (item: i, spot: s)))
                .ToList();
            if (open.Count == 0)
                return;
            index = (index + 1) % open.Count;
            // Otočená stejná budova: důvod už zná UpdateBuilt, pravidla by ho přepsala obecnějším.
            if (!UpdateBuilt(open[index].item, open[index].spot))
                UpdateRules(open[index].item, open[index].spot);
        }

        /// <summary>Zjistí, jestli už je místo zadané nebo hotové.</summary>
        /// <returns>true = stav je určený, pravidla stavby netřeba zkoušet.</returns>
        private static bool UpdateBuilt(PlanItem item, PlanSpot spot)
        {
            if (item.Action == ItemAction.Mark)
                return true;
            if (item.Action == ItemAction.Dig)
            {
                // Postavená dlaždice je také pevná, ale kopat se nemá.
                bool rock = Grid.Solid[spot.Cell] && !Grid.Foundation[spot.Cell];
                spot.State = rock ? ItemState.Ready : ItemState.Done;
                return true;
            }

            var building = FindBuilding(item.Def, spot.Cell);
            if (building != null && building.Orientation == item.Orientation)
            {
                spot.State = building is BuildingComplete ? ItemState.Done : ItemState.Ordered;
                spot.Reason = null;
                return true;
            }
            if (spot.State >= ItemState.Ordered)
                spot.State = ItemState.Blocked; // zrušená nebo zbouraná stavba, důvod doplní kontrola pravidel
            if (building != null)
            {
                spot.State = ItemState.Conflict;
                spot.Reason = "Stojí tu, ale otočená jinak";
                return true;
            }
            return false;
        }

        /// <summary>Najde budovu daného typu s kotvou na políčku (hotovou i rozestavěnou).</summary>
        private static Building FindBuilding(BuildingDef def, int cell)
        {
            // Mosty se do své vrstvy nezapisují (BuildingDef.MarkArea), jen do vrstev portů → projít hotové budovy.
            if (def.BuildLocationRule == BuildLocationRule.Conduit || def.BuildLocationRule == BuildLocationRule.WireBridge
                || def.BuildLocationRule == BuildLocationRule.LogicBridge)
                return Components.BuildingCompletes.Items.FirstOrDefault(b => b.Def == def && b.GetCell() == cell);

            return At(def, cell, def.ObjectLayer) ?? At(def, cell, def.ReplacementLayer);
        }

        /// <summary>Budova daného typu ve vrstvě, jinak null.</summary>
        private static Building At(BuildingDef def, int cell, ObjectLayer layer)
        {
            if (layer == ObjectLayer.NumLayers)
                return null;
            var go = Grid.Objects[cell, (int)layer];
            var building = go == null ? null : go.GetComponent<Building>();
            return building != null && building.Def == def && !(building is BuildingPreview) && building.GetCell() == cell
                ? building : null;
        }

        /// <summary>Zeptá se pravidel hry, jestli by stavba na místě teď prošla.</summary>
        private static void UpdateRules(PlanItem item, PlanSpot spot)
        {
            bool ok = PlacementRules.Check(item.Def, spot.Cell, item.Orientation, out _, out string reason);
            if (!ok && PlacementRules.IsObstruction(reason))
            {
                string obstacle = PlacementRules.FindObstacle(item.Def, spot.Cell, item.Orientation);
                spot.State = ItemState.Conflict;
                spot.Reason = obstacle != null ? "Místo zabírá " + obstacle : STRINGS.UI.StripLinkFormatting(reason);
                return;
            }
            bool researched = PlacementRules.IsResearched(item.Def);
            spot.State = ok && researched ? ItemState.Ready : ItemState.Blocked;
            spot.Reason = !researched ? "Není vyzkoumáno"
                : ok ? null : STRINGS.UI.StripLinkFormatting(reason ?? "Hra to nedovolí");
        }
    }
}
