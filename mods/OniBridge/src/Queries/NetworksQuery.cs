using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OniBridge.Queries
{
    /// <summary>Nástroj networks: sítě drátů a trubek, co je na nich připojené, kolik tím teče a kde něco nenavazuje.</summary>
    internal static class NetworksQuery
    {
        /// <summary>Nejvyšší počet položek v každém seznamu, ať odpověď nezahltí konverzaci.</summary>
        private const int MaxItems = 40;
        private const float KelvinOffset = 273.15f;

        /// <param name="args">kind (power, liquid, gas, solid, logic), region {x, y, w, h} nepovinné.</param>
        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            string id = Args.Text(args, "kind");
            var kind = NetworkKind.Find(id) ?? throw new BridgeException($"Neznámý druh sítě '{id}' (power, liquid, gas, solid, logic).");
            var region = args["region"] is JObject r ? Region.Parse(r) : (Region?)null;
            bool InRegion(int cell)
            {
                var at = Grid.CellToXY(cell);
                return region == null || region.Value.Contains(at.x, at.y);
            }

            var cells = new Dictionary<UtilityNetwork, List<int>>();
            foreach (int cell in VisibleCells())
            {
                var network = kind.At(cell);
                if (network == null)
                    continue;
                if (!cells.TryGetValue(network, out var list))
                    cells[network] = list = new List<int>();
                list.Add(cell);
            }
            var chosen = cells.Where(n => n.Value.Any(InRegion)).OrderByDescending(n => n.Value.Count).ToList();
            var gaps = Gaps(kind, cells.Values.SelectMany(c => c)).Where(g => InRegion(g.from) || InRegion(g.to)).ToList();
            var ports = OpenPorts(kind).Where(p => InRegion(p.cell)).ToList();
            return new
            {
                kind = kind.Id,
                total = chosen.Count,
                networks = chosen.Take(MaxItems).Select(n => Describe(kind, n.Key, n.Value)).ToList(),
                // Sousední kusy, které spojené nejsou: buď zapomenutý spoj, nebo záměrně oddělené větve.
                touching_not_connected_total = gaps.Count,
                touching_not_connected = gaps.Take(MaxItems).Select(g => new
                {
                    from = Position(g.from), to = Position(g.to),
                    networks = new[] { kind.At(g.from).id, kind.At(g.to).id },
                }).ToList(),
                ports_without_connection_total = ports.Count,
                ports_without_connection = ports.Take(MaxItems).Select(p => new
                {
                    building = Names.Clean(p.building.Def.Name), id = p.building.Def.PrefabID, port = p.port, at = Position(p.cell),
                }).ToList(),
            };
        }

        /// <summary>Odkrytá políčka aktivního asteroidu.</summary>
        private static IEnumerable<int> VisibleCells()
        {
            var world = ClusterManager.Instance.activeWorld;
            for (int y = world.WorldOffset.y; y < world.WorldOffset.y + world.WorldSize.y; y++)
                for (int x = world.WorldOffset.x; x < world.WorldOffset.x + world.WorldSize.x; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (PlacementRules.IsCellVisible(cell, world.id))
                        yield return cell;
                }
        }

        /// <summary>Dvojice sousedních políček stejného rozvodu, která patří do různých sítí.</summary>
        private static IEnumerable<(int from, int to)> Gaps(NetworkKind kind, IEnumerable<int> cells)
        {
            foreach (int cell in cells)
                foreach (int next in new[] { Grid.CellRight(cell), Grid.CellAbove(cell) })
                {
                    if (!Grid.IsValidCell(next) || !PlacementRules.IsCellVisible(next, ClusterManager.Instance.activeWorldId))
                        continue;
                    var other = kind.At(next);
                    if (other != null && other != kind.At(cell))
                        yield return (cell, next);
                }
        }

        /// <summary>Hlavní přípojky budov, na kterých neleží trubka ani drát. Vedlejší přípojky a automatizaci nezahrnuje.</summary>
        private static IEnumerable<(Building building, string port, int cell)> OpenPorts(NetworkKind kind)
        {
            foreach (var building in Components.BuildingCompletes.Items)
            {
                if (!PlacementRules.IsCellVisible(building.GetCell(), ClusterManager.Instance.activeWorldId))
                    continue;
                var def = building.Def;
                bool input = kind.Id == "power" ? def.RequiresPowerInput : Carries(def.InputConduitType, kind);
                bool output = kind.Id == "power" ? def.RequiresPowerOutput : Carries(def.OutputConduitType, kind);
                int inputCell = kind.Id == "power" ? building.GetPowerInputCell() : building.GetUtilityInputCell();
                int outputCell = kind.Id == "power" ? building.GetPowerOutputCell() : building.GetUtilityOutputCell();
                if (input && kind.At(inputCell) == null)
                    yield return (building, "input", inputCell);
                if (output && kind.At(outputCell) == null)
                    yield return (building, "output", outputCell);
            }
        }

        private static bool Carries(ConduitType type, NetworkKind kind) =>
            (type == ConduitType.Liquid && kind.Id == "liquid") || (type == ConduitType.Gas && kind.Id == "gas")
            || (type == ConduitType.Solid && kind.Id == "solid");

        /// <summary>Popis jedné sítě; id platí jen do nejbližší přestavby rozvodu.</summary>
        private static object Describe(NetworkKind kind, UtilityNetwork network, List<int> cells)
        {
            var points = cells.Select(c => Grid.CellToXY(c)).ToList();
            int left = points.Min(p => p.x), bottom = points.Min(p => p.y);
            return new
            {
                network.id,
                pieces = cells.Count,
                area = new { x = left, y = bottom, w = points.Max(p => p.x) - left + 1, h = points.Max(p => p.y) - bottom + 1 },
                details = kind.Id == "power" ? Power(network)
                    : kind.Id == "logic" ? Logic((LogicCircuitNetwork)network)
                    : Flow(kind, (FlowUtilityNetwork)network, cells),
            };
        }

        /// <summary>Elektrický okruh: limit nejslabšího drátu, odběr, výroba a připojené budovy.</summary>
        private static object Power(UtilityNetwork network)
        {
            var manager = Game.Instance.circuitManager;
            ushort id = (ushort)network.id;
            float safe = manager.GetMaxSafeWattageForCircuit(id), needed = manager.GetWattsNeededWhenActive(id);
            return new
            {
                wire_limit_w = safe,
                used_w = manager.GetWattsUsedByCircuit(id),
                // Odběr, kdyby všechno běželo naráz; nad limitem se dráty poškozují.
                used_if_all_run_w = needed,
                can_overload = needed > safe,
                generated_w = manager.GetWattsGeneratedByCircuit(id),
                generated_max_w = manager.GetPotentialWattsGeneratedByCircuit(id),
                battery_kj = Math.Round(manager.GetBatteriesOnCircuit(id).Sum(b => b.JoulesAvailable) / 1000f, 1),
                generators = Limit(manager.GetGeneratorsOnCircuit(id).Select(g => Endpoint(g.gameObject, g.PowerCell))),
                batteries = Limit(manager.GetBatteriesOnCircuit(id).Select(b => Endpoint(b.gameObject, b.PowerCell))),
                transformers = Limit(manager.GetTransformersOnCircuit(id).Select(t => Endpoint(t.gameObject, t.PowerCell))),
                consumers = Limit(manager.GetConsumersOnCircuit(id).Select(c => (object)new
                {
                    name = Names.Clean(c.Name), at = Position(c.PowerCell), powered = c.IsPowered, max_w = c.WattsNeededWhenActive,
                })),
            };
        }

        /// <summary>Trubky nebo dopravník: co do nich přitéká, kam odtéká a co je uvnitř.</summary>
        private static object Flow(NetworkKind kind, FlowUtilityNetwork network, List<int> cells)
        {
            var contents = cells.Select(c => Content(kind, c)).Where(c => c.kg > 0f).ToList();
            return new
            {
                sources = Limit(network.sources.Select(s => Endpoint(s.GameObject, s.Cell))),
                sinks = Limit(network.sinks.Select(s => Endpoint(s.GameObject, s.Cell))),
                filled_pieces = contents.Count,
                contents = contents.GroupBy(c => c.element).OrderByDescending(g => g.Sum(c => c.kg)).Select(g => new
                {
                    id = g.Key.id.ToString(),
                    name = Names.Clean(g.Key.name),
                    kg = Math.Round(g.Sum(c => c.kg), 2),
                    avg_c = Math.Round(g.Average(c => c.kelvin) - KelvinOffset, 1),
                }).ToList(),
            };
        }

        /// <summary>Obsah jednoho kusu trubky nebo dopravníku; prázdný má kg 0.</summary>
        private static (Element element, float kg, float kelvin) Content(NetworkKind kind, int cell)
        {
            if (kind.Id == "solid")
            {
                var flow = Game.Instance.solidConduitFlow;
                var item = flow.GetPickupable(flow.GetContents(cell).pickupableHandle);
                return item == null ? (null, 0f, 0f)
                    : (item.PrimaryElement.Element, item.PrimaryElement.Mass, item.PrimaryElement.Temperature);
            }
            var contents = (kind.Id == "liquid" ? Game.Instance.liquidConduitFlow : Game.Instance.gasConduitFlow).GetContents(cell);
            return contents.mass <= 0f ? (null, 0f, 0f) : (ElementLoader.FindElementByHash(contents.element), contents.mass, contents.temperature);
        }

        private static object Logic(LogicCircuitNetwork network) => new
        {
            value = network.OutputValue,
            senders = Limit(network.Senders.Select(s => Position(s.GetLogicCell()))),
            receivers = Limit(network.Receivers.Select(r => Position(r.GetLogicCell()))),
        };

        private static List<object> Limit(IEnumerable<object> items) => items.Take(MaxItems).ToList();

        /// <summary>Budova připojená k síti a políčko její přípojky.</summary>
        private static object Endpoint(GameObject go, int cell)
        {
            var building = go == null ? null : go.GetComponent<Building>();
            return new { name = building == null ? null : Names.Clean(building.Def.Name), id = building?.Def.PrefabID, at = Position(cell) };
        }

        private static object Position(int cell)
        {
            var at = Grid.CellToXY(cell);
            return new { at.x, at.y };
        }
    }
}
