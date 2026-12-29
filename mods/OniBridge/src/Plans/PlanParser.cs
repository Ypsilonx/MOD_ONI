using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using OniBridge.Queries;

namespace OniBridge.Plans
{
    /// <summary>Převede JSON z nástroje show_plan na <see cref="BuildPlan"/> a ověří ho.</summary>
    internal static class PlanParser
    {
        /// <summary>Strop počtu míst v plánu: každé se kontroluje pravidly hry, víc by hru zaseklo.</summary>
        private const int MaxSpots = 200;

        /// <summary>Načte plán.</summary>
        /// <param name="args">title, steps[] → title, text, items[].</param>
        /// <param name="world">ID asteroidu, na kterém plán leží.</param>
        public static BuildPlan Parse(JObject args, int world)
        {
            var plan = new BuildPlan { Title = Args.Text(args, "title"), WorldId = world, Source = args };
            if (args["checks"] is JArray checks) // starší uložený plán je nemá
                plan.Checks.AddRange(checks.Where(c => c.Type == JTokenType.String).Select(c => (string)c));
            foreach (var stepJson in Objects(args, "steps"))
            {
                var step = new PlanStep { Title = Args.Text(stepJson, "title"), Text = Args.OptionalText(stepJson, "text") };
                step.Items.AddRange(Objects(stepJson, "items").Select(i => ParseItem(i, world)));
                plan.Steps.Add(step);
            }
            int spots = plan.Steps.Sum(s => s.Items.Sum(i => i.Spots.Count));
            if (spots > MaxSpots)
                throw new BridgeException($"Plán má {spots} míst, nejvýš jich může být {MaxSpots}. Rozděl ho.");
            return plan;
        }

        /// <summary>Neprázdné pole objektů.</summary>
        private static List<JObject> Objects(JObject args, string name)
        {
            var list = (args[name] as JArray)?.OfType<JObject>().ToList();
            return list != null && list.Count > 0
                ? list : throw new BridgeException($"'{name}' musí být neprázdné pole objektů.");
        }

        /// <summary>Načte jednu položku a rozloží ji na místa.</summary>
        private static PlanItem ParseItem(JObject json, int world)
        {
            string actionText = Args.OptionalText(json, "action") ?? "build";
            if (!Enum.TryParse(actionText, true, out ItemAction action) || !Enum.IsDefined(typeof(ItemAction), action))
                throw new BridgeException($"Neznámá akce '{actionText}' (build, dig, mark).");
            int x = Args.Int(json, "x"), y = Args.Int(json, "y");
            var item = new PlanItem { Action = action, Note = Args.OptionalText(json, "note") };

            if (action == ItemAction.Build)
            {
                item.Def = PlacementRules.FindDef(Args.Text(json, "building_id"));
                item.Name = STRINGS.UI.StripLinkFormatting(item.Def.Name);
                item.Orientation = PlacementRules.ParseOrientation(Args.OptionalText(json, "orientation") ?? "Neutral", item.Def);
                foreach (var (sx, sy) in Line(json, x, y, item.Def))
                    item.Spots.Add(BuildSpot(item, sx, sy, world));
                return item;
            }

            item.Name = action == ItemAction.Dig ? "Vykopat" : "Místo";
            int width = Args.OptionalInt(json, "width") ?? 1, height = Args.OptionalInt(json, "height") ?? 1;
            if (width < 1 || height < 1 || (long)width * height > MaxSpots)
                throw new BridgeException($"Plocha musí mít 1 až {MaxSpots} políček.");
            for (int dy = 0; dy < height; dy++)
                for (int dx = 0; dx < width; dx++)
                {
                    int cell = PlacementRules.ToCell(x + dx, y + dy);
                    RequireVisible(cell, x + dx, y + dy, world);
                    item.Spots.Add(new PlanSpot { Cell = cell, X = x + dx, Y = y + dy, Width = 1, Height = 1, State = ItemState.Ready });
                }
            return item;
        }

        /// <summary>Kotevní políčka: jedno, nebo rovná řada od x, y do to_x, to_y (trubky, dráty, dlaždice, žebříky).</summary>
        private static IEnumerable<(int x, int y)> Line(JObject json, int x, int y, BuildingDef def)
        {
            int toX = Args.OptionalInt(json, "to_x") ?? x, toY = Args.OptionalInt(json, "to_y") ?? y;
            if (toX == x && toY == y)
                return new[] { (x, y) };
            if (toX != x && toY != y)
                throw new BridgeException("Řada musí být vodorovná nebo svislá, zalomenou rozděl na víc položek.");
            if (def.WidthInCells != 1 || def.HeightInCells != 1)
                throw new BridgeException($"Řadu jde zadat jen u budov 1×1, {def.PrefabID} je větší.");
            // Rozsah ověřit dřív, než vznikne seznam: obří číslo by jinak zaplnilo paměť.
            PlacementRules.ToCell(x, y);
            PlacementRules.ToCell(toX, toY);
            int length = Math.Max(Math.Abs(toX - x), Math.Abs(toY - y));
            int stepX = Math.Sign(toX - x), stepY = Math.Sign(toY - y);
            return Enumerable.Range(0, length + 1).Select(i => (x + i * stepX, y + i * stepY)).ToList();
        }

        /// <summary>Místo budovy i s plochou, kterou po otočení zabere.</summary>
        private static PlanSpot BuildSpot(PlanItem item, int x, int y, int world)
        {
            int cell = PlacementRules.ToCell(x, y);
            if (!PlacementRules.IsAreaVisible(item.Def, cell, item.Orientation, world))
                throw new BridgeException($"{item.Name} na {x},{y}: neodkryté políčko nebo místo mimo asteroid.");
            int minX = x, minY = y, maxX = x, maxY = y;
            item.Def.RunOnArea(cell, item.Orientation, c =>
            {
                var p = Grid.CellToXY(c);
                minX = Math.Min(minX, p.x);
                minY = Math.Min(minY, p.y);
                maxX = Math.Max(maxX, p.x);
                maxY = Math.Max(maxY, p.y);
            });
            return new PlanSpot { Cell = cell, X = minX, Y = minY, Width = maxX - minX + 1, Height = maxY - minY + 1 };
        }

        private static void RequireVisible(int cell, int x, int y, int world)
        {
            if (!PlacementRules.IsCellVisible(cell, world))
                throw new BridgeException($"Políčko {x},{y} je neodkryté nebo mimo asteroid.");
        }
    }
}
