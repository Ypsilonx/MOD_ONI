using System;
using System.Collections.Generic;
using System.Linq;
using BuildAdvisor.Core.Model;

namespace BuildAdvisor.Core
{
    /// <summary>Vybírá materiály z kolonie pro roli návodu.</summary>
    public static class RoleResolver
    {
        /// <summary>
        /// Vrátí prvky, které splňují podmínky role, seřazené: nejdřív podle dostupnosti
        /// (<see cref="Availability"/>), pak podle cíle role, nakonec podle názvu.
        /// </summary>
        /// <param name="role">Role s požadavky.</param>
        /// <param name="snapshot">Snímek kolonie.</param>
        public static List<MaterialChoice> Rank(MaterialRole role, ColonySnapshot snapshot)
        {
            return snapshot.Elements
                .Where(e => Matches(role, e))
                .Select(e => new MaterialChoice { Element = e, Availability = GetAvailability(role, e) })
                .OrderBy(c => c.Availability)
                .ThenBy(c => GoalKey(role.Goal, c.Element))
                .ThenBy(c => c.Element.Name, StringComparer.CurrentCulture)
                .ToList();
        }

        /// <summary>Vyhodnotí roli: nejlepší použitelný materiál a případný lepší, zatím nedostupný.</summary>
        /// <param name="role">Role s požadavky.</param>
        /// <param name="snapshot">Snímek kolonie.</param>
        public static RoleReport Evaluate(MaterialRole role, ColonySnapshot snapshot)
        {
            var candidates = Rank(role, snapshot);
            var best = candidates.FirstOrDefault(c => c.IsUsable);

            MaterialChoice better = null;
            if (role.Goal != RoleGoal.None)
            {
                // Nejlepší podle cíle bez ohledu na dostupnost; tip jen když je opravdu lepší než best.
                var top = candidates.OrderBy(c => GoalKey(role.Goal, c.Element)).FirstOrDefault();
                if (top != null && !top.IsUsable
                    && (best == null || GoalKey(role.Goal, top.Element) < GoalKey(role.Goal, best.Element)))
                    better = top;
            }

            return new RoleReport { Role = role, Best = best, BetterOption = better, Candidates = candidates };
        }

        /// <summary>Splňuje prvek podmínky role (kategorie, skupenství, teploty přechodů)?</summary>
        private static bool Matches(MaterialRole role, ElementInfo e)
        {
            if (role.Category != null && !e.Tags.Contains(role.Category))
                return false;
            if (role.State != MaterialState.Any && role.State != e.State)
                return false;
            if (role.MinHighTempC.HasValue && e.HighTempC < role.MinHighTempC.Value)
                return false;
            // Pevné látky nemají spodní přechod (ve hře 0 K), podmínka se na ně nevztahuje.
            if (role.MaxLowTempC.HasValue && e.State != MaterialState.Solid && e.LowTempC > role.MaxLowTempC.Value)
                return false;
            return true;
        }

        /// <summary>Dostupnost prvku pro roli. Kapaliny a plyny ve světě nejdou spočítat, stačí objevení.</summary>
        private static Availability GetAvailability(MaterialRole role, ElementInfo e)
        {
            bool fluid = e.State == MaterialState.Liquid || e.State == MaterialState.Gas;
            if (fluid && (e.Discovered || e.AvailableKg > 0))
                return Availability.InWorld;
            if (!e.Discovered && e.AvailableKg <= 0)
                return Availability.NotDiscovered;

            float needed = role.MinKg > 0 ? role.MinKg : float.Epsilon;
            return e.AvailableKg >= needed ? Availability.Enough : Availability.NotEnough;
        }

        /// <summary>Klíč řazení podle cíle: menší = lepší.</summary>
        private static float GoalKey(RoleGoal goal, ElementInfo e)
        {
            switch (goal)
            {
                case RoleGoal.MinConductivity: return e.Conductivity;
                case RoleGoal.MaxConductivity: return -e.Conductivity;
                case RoleGoal.MaxHeatCapacity: return -e.HeatCapacity;
                case RoleGoal.MaxOverheat: return -e.OverheatModC;
                default: return 0f;
            }
        }
    }
}
