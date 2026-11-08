using System;
using System.Collections.Generic;

namespace BuildAdvisor.Core
{
    /// <summary>Obdélník ve schématu (sloupec a řádek znaku, šířka a výška ve znacích), kam patří ikona budovy.</summary>
    public class IconRegion
    {
        /// <summary>ID budovy, jejíž ikona se kreslí.</summary>
        public string BuildingId { get; set; }

        /// <summary>Levý sloupec (index znaku v řádku).</summary>
        public int Col { get; set; }

        /// <summary>Horní řádek schématu.</summary>
        public int Row { get; set; }

        /// <summary>Šířka ve znacích.</summary>
        public int Width { get; set; }

        /// <summary>Výška v řádcích.</summary>
        public int Height { get; set; }

        /// <summary>Dlaždice (zeď, podlaha): kreslí se přesně do buňky, bez zvětšení.</summary>
        public bool IsTile { get; set; }
    }

    /// <summary>Schéma připravené ke kreslení: text bez znaků ikon a seznam ikon.</summary>
    public class SchemaLayout
    {
        /// <summary>Řádky schématu, znaky ikon nahrazené mezerou.</summary>
        public List<string> Lines { get; } = new List<string>();

        /// <summary>Ikony budov s pozicí ve znacích.</summary>
        public List<IconRegion> Icons { get; } = new List<IconRegion>();

        /// <summary>
        /// Najde ve schématu souvislé plochy znaků, které mají ikonu, a rozdělí je podle velikosti budovy
        /// (např. „TTTTT“ přes 3 řádky = jedna turbína 5×3, rám ze „W“ = dlaždice po jedné).
        /// </summary>
        /// <param name="schema">Řádky schématu z návodu.</param>
        /// <param name="icons">Znak → ID budovy.</param>
        /// <param name="sizeOf">Velikost budovy (šířka, výška) a zda je to dlaždice; null = hra budovu nezná, znak zůstane jako text.</param>
        public static SchemaLayout Build(IList<string> schema, IDictionary<string, string> icons, Func<string, (int w, int h, bool tile)?> sizeOf)
        {
            var layout = new SchemaLayout();
            var grid = new char[schema.Count][];
            for (int r = 0; r < schema.Count; r++)
                grid[r] = schema[r].ToCharArray();

            var known = new Dictionary<char, (string id, int w, int h, bool tile)>();
            foreach (var kv in icons)
            {
                var size = sizeOf(kv.Value);
                if (kv.Key.Length == 1 && size != null)
                    known[kv.Key[0]] = (kv.Value, size.Value.w, size.Value.h, size.Value.tile);
            }

            var seen = new HashSet<(int r, int c)>();
            for (int r = 0; r < grid.Length; r++)
            {
                for (int c = 0; c < grid[r].Length; c++)
                {
                    char ch = grid[r][c];
                    if (!known.TryGetValue(ch, out var b) || seen.Contains((r, c)))
                        continue;
                    var cells = Flood(grid, r, c, ch, seen);
                    AddRegions(layout.Icons, cells, b.id, b.w, b.h, b.tile);
                }
            }

            foreach (var row in grid)
            {
                for (int c = 0; c < row.Length; c++)
                    if (known.ContainsKey(row[c]))
                        row[c] = ' ';
                layout.Lines.Add(new string(row));
            }
            return layout;
        }

        /// <summary>Souvislá plocha stejného znaku (sousedé vlevo, vpravo, nahoře, dole).</summary>
        private static List<(int r, int c)> Flood(char[][] grid, int r0, int c0, char ch, HashSet<(int r, int c)> seen)
        {
            var cells = new List<(int r, int c)>();
            var stack = new Stack<(int r, int c)>();
            stack.Push((r0, c0));
            seen.Add((r0, c0));
            while (stack.Count > 0)
            {
                var (r, c) = stack.Pop();
                cells.Add((r, c));
                foreach (var (dr, dc) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
                {
                    int nr = r + dr, nc = c + dc;
                    if (nr < 0 || nr >= grid.Length || nc < 0 || nc >= grid[nr].Length)
                        continue;
                    if (grid[nr][nc] == ch && seen.Add((nr, nc)))
                        stack.Push((nr, nc));
                }
            }
            return cells;
        }

        /// <summary>
        /// Plochu převede na ikony: budovy 1×1 po buňkách (dlaždice bez zvětšení); plný obdélník dělitelný velikostí budovy
        /// na budovy vedle sebe; jinak jedna ikona přes celou plochu.
        /// </summary>
        private static void AddRegions(List<IconRegion> output, List<(int r, int c)> cells, string id, int w, int h, bool tile)
        {
            if (w == 1 && h == 1)
            {
                foreach (var (r, c) in cells)
                    output.Add(new IconRegion { BuildingId = id, Col = c, Row = r, Width = 1, Height = 1, IsTile = tile });
                return;
            }

            int minR = int.MaxValue, minC = int.MaxValue, maxR = int.MinValue, maxC = int.MinValue;
            foreach (var (r, c) in cells)
            {
                minR = Math.Min(minR, r);
                minC = Math.Min(minC, c);
                maxR = Math.Max(maxR, r);
                maxC = Math.Max(maxC, c);
            }
            int width = maxC - minC + 1, height = maxR - minR + 1;
            bool fullRect = cells.Count == width * height;

            if (fullRect && width % w == 0 && height % h == 0)
            {
                for (int r = minR; r <= maxR; r += h)
                    for (int c = minC; c <= maxC; c += w)
                        output.Add(new IconRegion { BuildingId = id, Col = c, Row = r, Width = w, Height = h });
                return;
            }
            output.Add(new IconRegion { BuildingId = id, Col = minC, Row = minR, Width = width, Height = height });
        }
    }
}
