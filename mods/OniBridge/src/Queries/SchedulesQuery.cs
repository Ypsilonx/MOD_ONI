using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Nástroj list_schedules: denní režimy a kdo podle nich žije.</summary>
    internal static class SchedulesQuery
    {
        private const int HoursPerDay = 24;

        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            return new
            {
                current_hour = ScheduleManager.GetCurrentHour(),
                schedules = ScheduleManager.Instance.GetSchedules().Select(s => new
                {
                    name = s.name,
                    duplicants = s.GetAssigned().Where(r => r.Get() != null).Select(r => Names.Clean(r.Get().GetProperName())).ToList(),
                    // Režim může mít víc denních rozvrhů, které se střídají.
                    days = Enumerable.Range(0, s.GetBlocks().Count / HoursPerDay)
                        .Select(day => Runs(s.GetBlocks().Skip(day * HoursPerDay).Take(HoursPerDay)))
                        .ToList(),
                }).ToList(),
            };
        }

        /// <summary>Spojí stejné hodiny za sebou do úseků; from a to jsou hodiny 0–23 včetně.</summary>
        private static List<object> Runs(IEnumerable<ScheduleBlock> hours)
        {
            var groups = hours.Select(h => h.GroupId).ToList();
            var runs = new List<object>();
            for (int from = 0, i = 1; i <= groups.Count; i++)
            {
                if (i < groups.Count && groups[i] == groups[from])
                    continue;
                runs.Add(new
                {
                    from,
                    to = i - 1,
                    id = groups[from],
                    name = Names.Clean(Db.Get().ScheduleGroups.Get(groups[from]).Name),
                });
                from = i;
            }
            return runs;
        }
    }
}
