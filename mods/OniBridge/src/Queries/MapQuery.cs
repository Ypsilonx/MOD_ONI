using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>
    /// Nástroj map_region: výřez aktivního asteroidu jako mřížka znaků s legendou. Jeden znak je políčko, nebo
    /// blok políček (scale) pro celkový přehled. Neodkrytá políčka se vrací jako „?“.
    /// </summary>
    internal static class MapQuery
    {
        /// <summary>Nejvyšší počet znaků na šířku i výšku; víc by zahltilo odpověď.</summary>
        private const int MaxSide = 96;
        private const int MaxScale = 16;
        private const float KelvinOffset = 273.15f;

        /// <summary>Horní meze teplotních pásem ve °C pro znaky a, b, c…; poslední pásmo je bez meze.</summary>
        private static readonly int[] TemperatureLimits = { -20, 0, 10, 20, 30, 40, 60, 80, 100, 150, 300 };
        /// <summary>Horní meze tlaku plynu v kg na políčko pro znaky 0, 1, 2…; poslední pásmo je bez meze.</summary>
        private static readonly float[] PressureLimits = { 0.1f, 0.5f, 1f, 2f, 4f, 20f };

        /// <summary>Souhrn jednoho znaku legendy.</summary>
        private sealed class Entry
        {
            public string Id, Name;
            public int Cells;
            public double Kg, Kelvin;
        }

        /// <param name="args">x, y (levý dolní roh), w, h (v políčkách), layer, scale (nepovinné, výchozí 1).</param>
        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            int scale = Args.OptionalInt(args, "scale") ?? 1;
            if (scale < 1 || scale > MaxScale)
                throw new BridgeException($"scale musí být 1 až {MaxScale}.");
            var region = Region.Parse(args);
            int columns = (region.W + scale - 1) / scale, lines = (region.H + scale - 1) / scale;
            if (columns > MaxSide || lines > MaxSide)
                throw new BridgeException($"Výřez {columns}×{lines} znaků je moc velký, nejvýš {MaxSide}×{MaxSide}. Zmenši ho nebo zvyš scale.");

            string layer = Args.OptionalText(args, "layer") ?? "elements";
            var legend = new Dictionary<char, Entry>();
            var symbol = SymbolFor(layer, legend);
            var rows = new List<string>();
            for (int line = lines - 1; line >= 0; line--)
            {
                var row = new char[columns];
                for (int column = 0; column < columns; column++)
                    row[column] = Block(region, column * scale, line * scale, scale, symbol);
                rows.Add(new string(row));
            }
            return new
            {
                layer,
                x = region.X,
                y = region.Y,
                w = region.W,
                h = region.H,
                scale,
                // První řádek je nejvyšší; řádek i začíná na y = top_y - i * scale.
                top_y = region.Y + (lines - 1) * scale,
                rows,
                legend = legend.OrderByDescending(l => l.Value.Cells).ToDictionary(l => l.Key.ToString(), l => Describe(l.Value)),
            };
        }

        /// <summary>Nejčastější znak v bloku; neodkrytý je blok jen tehdy, když je neodkrytý celý.</summary>
        private static char Block(Region region, int dx, int dy, int scale, Func<int, char> symbol)
        {
            var counts = new Dictionary<char, int>();
            for (int y = dy; y < Math.Min(dy + scale, region.H); y++)
                for (int x = dx; x < Math.Min(dx + scale, region.W); x++)
                {
                    int cell = Grid.XYToCell(region.X + x, region.Y + y);
                    if (!PlacementRules.IsCellVisible(cell, ClusterManager.Instance.activeWorldId))
                        continue;
                    char c = symbol(cell);
                    counts.TryGetValue(c, out int n);
                    counts[c] = n + 1;
                }
            return counts.Count == 0 ? '?' : counts.OrderByDescending(c => c.Value).First().Key;
        }

        private static object Describe(Entry e) => e.Id == null
            ? (object)new { name = e.Name, cells = e.Cells }
            : new { id = e.Id, name = e.Name, cells = e.Cells, avg_kg = Math.Round(e.Kg / e.Cells, 2), avg_c = Math.Round(e.Kelvin / e.Cells - KelvinOffset, 1) };

        /// <summary>Vrátí funkci políčko → znak pro danou vrstvu; legendu plní za běhu.</summary>
        private static Func<int, char> SymbolFor(string layer, Dictionary<char, Entry> legend)
        {
            // Pevný znak bez podrobností.
            char Fixed(char c, string name)
            {
                if (!legend.TryGetValue(c, out var entry))
                    legend[c] = entry = new Entry { Name = name };
                entry.Cells++;
                return c;
            }

            switch (layer)
            {
                case "elements":
                    var elementSymbols = new Symbols();
                    return cell =>
                    {
                        if (Grid.Foundation[cell])
                            return Fixed('#', "postavená dlaždice nebo dveře");
                        var element = Grid.Element[cell];
                        if (element.IsVacuum)
                            return Fixed('.', "vakuum");
                        // Pevné látky velkými písmeny, plyny malými, kapaliny číslicemi.
                        string pool = element.IsSolid ? Symbols.Upper : element.IsLiquid ? Symbols.Digits : Symbols.Lower;
                        char c = elementSymbols.Get(element.id.ToString(), pool);
                        if (c == Symbols.Overflow)
                            return Fixed(c, "další prvky");
                        if (!legend.TryGetValue(c, out var entry))
                            legend[c] = entry = new Entry { Id = element.id.ToString(), Name = Names.Clean(element.name) };
                        entry.Cells++;
                        entry.Kg += Grid.Mass[cell];
                        entry.Kelvin += Grid.Temperature[cell];
                        return c;
                    };
                case "buildings":
                    var buildingSymbols = new Symbols();
                    return cell =>
                    {
                        // Automatizace (i PyCPU) má vlastní vrstvu, v té hlavní by chyběla.
                        var go = Grid.Objects[cell, (int)ObjectLayer.Building] ?? Grid.Objects[cell, (int)ObjectLayer.LogicGate];
                        var building = go == null ? null : go.GetComponent<Building>();
                        if (building != null && !(building is BuildingPreview) && !building.Def.IsTilePiece)
                        {
                            char c = buildingSymbols.Get(building.Def.PrefabID, Symbols.Upper + Symbols.Lower + Symbols.Digits);
                            return Fixed(c, c == Symbols.Overflow ? "další budovy"
                                : $"{building.Def.PrefabID}: {Names.Clean(building.Def.Name)}");
                        }
                        if (Grid.HasLadder[cell])
                            return Fixed('=', "žebřík nebo tyč");
                        if (Grid.HasDoor[cell])
                            return Fixed('|', "dveře");
                        if (Grid.Foundation[cell])
                            return Fixed('#', "postavená dlaždice");
                        return Grid.Solid[cell] ? Fixed('%', "hornina") : Grid.IsLiquid(cell) ? Fixed('~', "kapalina") : Fixed('.', "volno");
                    };
                case "temperature":
                    return cell => Grid.Element[cell].IsVacuum
                        ? Fixed('.', "vakuum") : Band((char)'a', TemperatureLimits, Grid.Temperature[cell] - KelvinOffset, "°C", Fixed);
                case "pressure":
                    return cell => Grid.Solid[cell] ? Fixed('#', "pevné")
                        : Grid.IsLiquid(cell) ? Fixed('~', "kapalina")
                        : Grid.Element[cell].IsVacuum ? Fixed('.', "vakuum")
                        : Band('0', PressureLimits, Grid.Mass[cell], "kg plynu", Fixed);
                case "reachable":
                    return cell => MinionGroupProber.Get().IsReachable(cell) ? Fixed('+', "dupliňáci sem dojdou")
                        : Grid.Solid[cell] ? Fixed('#', "pevné") : Fixed('-', "volné, ale nedostupné");
                default:
                    var kind = NetworkKind.Find(layer) ?? throw new BridgeException($"Neznámá vrstva '{layer}' "
                        + "(elements, buildings, temperature, pressure, reachable, power, liquid, gas, solid, logic).");
                    var networkSymbols = new Symbols();
                    return cell =>
                    {
                        var network = kind.At(cell);
                        if (network == null)
                            return Grid.Solid[cell] ? Fixed('#', "pevné, bez rozvodu") : Fixed('.', "bez rozvodu");
                        char c = networkSymbols.Get(network.id.ToString(), Symbols.Upper + Symbols.Lower + Symbols.Digits);
                        return Fixed(c, c == Symbols.Overflow ? "další sítě" : $"síť {network.id}");
                    };
            }
        }

        /// <summary>Znak pásma, do kterého hodnota patří.</summary>
        private static char Band<T>(char first, T[] limits, float value, string unit, Func<char, string, char> add) where T : IConvertible
        {
            int i = 0;
            while (i < limits.Length && value >= Convert.ToSingle(limits[i]))
                i++;
            string name = i == 0 ? $"pod {limits[0]} {unit}"
                : i == limits.Length ? $"od {limits[i - 1]} {unit}" : $"{limits[i - 1]} až {limits[i]} {unit}";
            return add((char)(first + i), name);
        }

        /// <summary>Přiděluje znaky v pořadí, v jakém se věci na mapě objeví.</summary>
        private sealed class Symbols
        {
            public const string Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ", Lower = "abcdefghijklmnopqrstuvwxyz", Digits = "123456789";
            /// <summary>Znak pro všechno, na co už písmena nezbyla.</summary>
            public const char Overflow = '*';
            private readonly Dictionary<string, char> assigned = new Dictionary<string, char>();
            private readonly HashSet<char> used = new HashSet<char>();

            public char Get(string id, string pool)
            {
                if (assigned.TryGetValue(id, out char c))
                    return c;
                c = pool.FirstOrDefault(p => !used.Contains(p));
                if (c == default(char))
                    c = Overflow;
                else
                    used.Add(c);
                return assigned[id] = c;
            }
        }
    }
}
