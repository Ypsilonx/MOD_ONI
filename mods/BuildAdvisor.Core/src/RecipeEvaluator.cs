using System.Linq;
using System.Text.RegularExpressions;
using BuildAdvisor.Core.Model;

namespace BuildAdvisor.Core
{
    /// <summary>Vyhodnotí návod proti snímku kolonie: co jde postavit a co chybí na každou úroveň.</summary>
    public static class RecipeEvaluator
    {
        /// <summary>Zástupný symbol materiálu v postupu stavby: „{idRole}“.</summary>
        public static readonly Regex RolePlaceholder = new Regex(@"\{(\w+)\}");

        /// <summary>Vyhodnotí všechny úrovně návodu.</summary>
        /// <param name="recipe">Načtený (platný) návod.</param>
        /// <param name="snapshot">Snímek kolonie.</param>
        public static RecipeReport Evaluate(Recipe recipe, ColonySnapshot snapshot)
        {
            var report = new RecipeReport { Recipe = recipe };
            for (int i = 0; i < recipe.Levels.Count; i++)
            {
                var level = EvaluateLevel(recipe.Levels[i], snapshot);
                report.Levels.Add(level);
                // Úrovně nejsou kumulativní (vyšší může mít jiné budovy), proto nejvyšší splněná, ne první nesplněná.
                if (level.Satisfied)
                    report.HighestSatisfiedLevel = i;
            }
            return report;
        }

        /// <summary>Vyhodnotí budovy a role jedné úrovně a sestaví seznam toho, co chybí.</summary>
        private static LevelReport EvaluateLevel(RecipeLevel level, ColonySnapshot snapshot)
        {
            var report = new LevelReport { Level = level };

            foreach (var slot in level.Buildings)
            {
                snapshot.Buildings.TryGetValue(slot.BuildingId, out var info);
                var b = new BuildingReport
                {
                    Slot = slot,
                    Name = info?.Name ?? slot.BuildingId,
                    Status = info?.Status ?? BuildingStatus.Unknown,
                };
                report.Buildings.Add(b);

                if (b.Status == BuildingStatus.NotResearched)
                    report.Missing.Add($"Budova {b.Name}: není vyzkoumaná");
                else if (b.Status == BuildingStatus.Unknown)
                    report.Missing.Add($"Budova {b.Name}: hra ji nezná (jiné DLC nebo chyba v návodu)");
            }

            foreach (var role in level.Roles)
            {
                var r = RoleResolver.Evaluate(role, snapshot);
                report.Roles.Add(r);
                if (r.Best == null)
                    report.Missing.Add($"{RoleLabel(role, report)}: {DescribeShortage(r)}");
            }

            report.Steps = ResolveTexts(level.Steps, report);
            report.Settings = ResolveTexts(level.Settings, report);
            report.Troubleshooting = ResolveTexts(level.Troubleshooting, report);
            return report;
        }

        /// <summary>Dosadí do textů za „{role}“ konkrétní materiál.</summary>
        private static System.Collections.Generic.List<string> ResolveTexts(System.Collections.Generic.List<string> texts, LevelReport level) =>
            texts.Select(t => RolePlaceholder.Replace(t, m => MaterialName(m.Groups[1].Value, level))).ToList();

        /// <summary>
        /// Popisek role pro hráče: u stavebního materiálu „Materiál na X“ (název role je jen interní),
        /// jinak název role z návodu (např. „Chladivo do potrubí“).
        /// </summary>
        public static string RoleLabel(MaterialRole role, LevelReport level)
        {
            var buildings = level.Buildings.Where(b => b.Slot.RoleId == role.Id).Select(b => b.Name).ToList();
            return buildings.Count > 0 ? $"Materiál na {string.Join(", ", buildings)}" : role.Name;
        }

        /// <summary>Konkrétní materiál za zástupný symbol: nejlepší dostupný, jinak nejbližší s poznámkou.</summary>
        private static string MaterialName(string roleId, LevelReport level)
        {
            var r = level.Roles.FirstOrDefault(x => x.Role.Id == roleId);
            if (r == null)
                return $"{{{roleId}}}";
            if (r.Best != null)
                return r.Best.Element.Name;
            var nearest = r.Candidates.FirstOrDefault();
            return nearest != null ? $"{nearest.Element.Name} (zatím nemáš)" : "vhodný materiál (žádný není)";
        }

        /// <summary>Popis, proč role nemá použitelný materiál (nejbližší kandidát, nebo žádný).</summary>
        private static string DescribeShortage(RoleReport r)
        {
            var nearest = r.Candidates.FirstOrDefault();
            if (nearest == null)
                return "žádný materiál ve hře nesplňuje podmínky";
            string state;
            if (nearest.Availability != Availability.NotEnough)
                state = "zatím neobjeveno";
            else if (r.Role.MinKg > 0)
                state = $"máš jen {nearest.Element.AvailableKg:F0} kg z {r.Role.MinKg:F0} kg";
            else
                state = "nemáš ho ve skladu";
            return $"nejbližší je {nearest.Element.Name} ({state})";
        }
    }
}
