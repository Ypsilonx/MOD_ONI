using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Nástroj research_status: běžící výzkum, fronta a co jde začít zkoumat.</summary>
    internal static class ResearchQuery
    {
        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            var active = Research.Instance.GetActiveResearch();
            var techs = Db.Get().Techs.resources;
            return new
            {
                active = active == null ? null : new
                {
                    id = active.tech.Id,
                    name = Names.Clean(active.tech.Name),
                    percent = (int)(active.GetTotalPercentageComplete() * 100f),
                },
                queue = Research.Instance.GetResearchQueue().Select(t => Names.Clean(t.tech.Name)).ToList(),
                completed = techs.Where(t => t.IsComplete()).Select(t => Names.Clean(t.Name)).ToList(),
                available = techs.Where(t => !t.IsComplete() && t.ArePrerequisitesComplete()).Select(t => new
                {
                    id = t.Id,
                    name = Names.Clean(t.Name),
                    cost = t.costsByResearchTypeID.Where(c => c.Value > 0f).ToDictionary(c => c.Key, c => (int)c.Value),
                    unlocks = t.unlockedItems.Select(i => Names.Clean(i.Name)).ToList(),
                }).ToList(),
            };
        }
    }
}
