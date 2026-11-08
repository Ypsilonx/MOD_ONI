using System.Linq;
using BuildAdvisor.Core.Model;

namespace BuildAdvisor.Core
{
    /// <summary>Vyhodnotí návod proti snímku kolonie: co jde postavit a co chybí na každou úroveň.</summary>
    public static class RecipeEvaluator
    {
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
                    report.Missing.Add($"{role.Name}: {DescribeShortage(r)}");
            }
            return report;
        }

        /// <summary>Popis, proč role nemá použitelný materiál (nejbližší kandidát, nebo žádný).</summary>
        private static string DescribeShortage(RoleReport r)
        {
            var nearest = r.Candidates.FirstOrDefault();
            if (nearest == null)
                return "žádný materiál ve hře nesplňuje podmínky";
            string state = nearest.Availability == Availability.NotEnough
                ? $"máš jen {nearest.Element.AvailableKg:F0} kg z {r.Role.MinKg:F0} kg"
                : "zatím neobjeveno";
            return $"nejbližší je {nearest.Element.Name} ({state})";
        }
    }
}
