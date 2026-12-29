using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using OniBridge.Queries;

namespace OniBridge.Actions
{
    /// <summary>Zásahy do celé kolonie: výzkum a denní režimy.</summary>
    internal static class ColonyActions
    {
        private const int HoursPerDay = 24;

        /// <summary>set_research: začne zkoumat technologii i s chybějícími předchozími, jako kliknutí na obrazovce výzkumu.</summary>
        /// <param name="args">tech_id. Dosavadní fronta se nahradí, rozpracované body zůstanou.</param>
        public static object SetResearch(JObject args)
        {
            ActionGate.Require();
            string id = Args.Text(args, "tech_id");
            var tech = Db.Get().Techs.TryGet(id);
            if (tech == null)
                throw new BridgeException($"Neznámá technologie '{id}'.");
            if (tech.IsComplete())
                throw new BridgeException($"{Names.Clean(tech.Name)} už je vyzkoumaná.");

            var before = QueueNames();
            Research.Instance.SetActiveResearch(tech, true);
            ActionGate.Log($"výzkum {id}");
            return new { before, after = QueueNames() };
        }

        /// <summary>set_schedule: upraví režim daného jména, nebo založí nový, a případně do něj přesune dupliňáky.</summary>
        /// <param name="args">name, hours[24] (ID druhu hodiny), duplicants[] (nepovinné).</param>
        public static object SetSchedule(JObject args)
        {
            ActionGate.Require();
            string name = Args.Text(args, "name");
            var hours = Texts(args, "hours");
            var names = Texts(args, "duplicants");
            if (hours.Count != HoursPerDay)
                throw new BridgeException($"Režim musí mít přesně {HoursPerDay} hodin, přišlo {hours.Count}.");
            // Všechno ověřit dřív, než se něco změní, ať nezůstane napůl.
            var groups = hours.Select(h => Db.Get().ScheduleGroups.TryGet(h) ?? throw new BridgeException(
                $"Neznámý druh hodiny '{h}' (možnosti: {string.Join(", ", Db.Get().ScheduleGroups.allGroups.Select(g => g.Id))}).")).ToList();
            var members = names.Select(n => DuplicantActions.Find(n).GetComponent<Schedulable>()).ToList();
            var schedule = ScheduleManager.Instance.GetSchedules().FirstOrDefault(s => s.name == name);
            if (schedule != null && schedule.GetBlocks().Count != HoursPerDay)
                throw new BridgeException($"Režim '{name}' má víc střídajících se dnů, ten zatím měnit neumím.");

            bool created = schedule == null;
            var before = created ? null : schedule.GetBlocks().Select(b => b.GroupId).ToList();
            if (created)
                schedule = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, name, true);
            for (int i = 0; i < HoursPerDay; i++)
                if (schedule.GetBlock(i).GroupId != groups[i].Id)
                    schedule.SetBlockGroup(i, groups[i]);
            foreach (var member in members)
            {
                ScheduleManager.Instance.GetSchedule(member)?.Unassign(member);
                schedule.Assign(member);
            }
            ActionGate.Log($"režim „{name}“ {(created ? "založen" : "upraven")}, přesunuto: {string.Join(", ", names)}");
            return new
            {
                name,
                created,
                before,
                after = schedule.GetBlocks().Select(b => b.GroupId).ToList(),
                duplicants = schedule.GetAssigned().Where(r => r.Get() != null).Select(r => Names.Clean(r.Get().GetProperName())).ToList(),
            };
        }

        private static List<string> QueueNames() =>
            Research.Instance.GetResearchQueue().Select(t => Names.Clean(t.tech.Name)).ToList();

        /// <summary>Pole textů, chybějící = prázdné.</summary>
        private static List<string> Texts(JObject args, string name) =>
            (args[name] as JArray)?.Select(t => t.Type == JTokenType.String
                ? (string)t : throw new BridgeException($"'{name}' musí být pole textů.")).ToList() ?? new List<string>();
    }
}
