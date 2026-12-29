using System.Linq;
using Klei.AI;
using Newtonsoft.Json.Linq;
using Condition = MinionResume.SkillMasteryConditions;

namespace OniBridge.Queries
{
    /// <summary>Nástroj list_duplicants: stav, vlastnosti, zájmy, dovednosti a priority dupliňáků.</summary>
    internal static class DuplicantsQuery
    {
        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            return new { duplicants = Components.LiveMinionIdentities.Items.Select(Describe).ToList() };
        }

        /// <summary>Popíše jednoho dupliňáka.</summary>
        private static object Describe(MinionIdentity minion)
        {
            var db = Db.Get();
            var resume = minion.GetComponent<MinionResume>();
            var consumer = minion.GetComponent<ChoreConsumer>();
            var traits = minion.GetComponent<Traits>();
            return new
            {
                name = Names.Clean(minion.GetProperName()),
                model = minion.model.Name,
                world = minion.GetMyWorldId(),
                stress_percent = Amount(db.Amounts.Stress, minion),
                kcal = Amount(db.Amounts.Calories, minion) / 1000,
                health = Amount(db.Amounts.HitPoints, minion),
                morale = Value(db.Attributes.QualityOfLife, minion),
                morale_needed = Value(db.Attributes.QualityOfLifeExpectation, minion),
                schedule = minion.GetComponent<Schedulable>()?.GetSchedule()?.name,
                traits = traits.TraitList.Select(t => new { name = Names.Clean(t.GetName()), positive = t.PositiveTrait }).ToList(),
                interests = resume.AptitudeBySkillGroup
                    .Where(a => a.Value > 0f)
                    .Select(a => db.SkillGroups.TryGet(a.Key))
                    .Where(g => g != null)
                    .Select(g => Names.Clean(g.Name))
                    .ToList(),
                free_skill_points = resume.AvailableSkillpoints,
                skills = resume.MasteryBySkillID
                    .Where(s => s.Value)
                    .Select(s => db.Skills.TryGet(s.Key))
                    .Where(s => s != null)
                    .Select(s => new { id = s.Id, name = Names.Clean(s.Name) })
                    .ToList(),
                next_skills = NextSkills(minion, resume),
                // Priorita 0 = zakázáno hráčem, 3 = běžná, 5 = nejvyšší.
                jobs = db.ChoreGroups.resources
                    .Where(g => g.userPrioritizable)
                    .Select(g => new
                    {
                        id = g.Id,
                        name = Names.Clean(g.Name),
                        level = consumer.GetAssociatedSkillLevel(g),
                        priority = consumer.IsPermittedByUser(g) ? consumer.GetPersonalPriority(g) : 0,
                        refuses = traits.IsChoreGroupDisabled(g),
                    })
                    .ToList(),
            };
        }

        /// <summary>Dovednosti, na které má splněné předchozí; volné body se nehlídají, jsou zvlášť.</summary>
        private static object NextSkills(MinionIdentity minion, MinionResume resume) =>
            Db.Get().Skills.resources
                .Where(s => !s.deprecated && Game.IsCorrectDlcActiveForCurrentSave(s) && !resume.HasMasteredSkill(s.Id)
                    && (s.requiredDuplicantModel == null || minion.model == s.requiredDuplicantModel))
                .Select(s => (skill: s, conditions: resume.GetSkillMasteryConditions(s.Id)))
                .Where(s => !s.conditions.Contains(Condition.UnableToLearn) && !s.conditions.Contains(Condition.MissingPreviousSkill))
                .Select(s => new
                {
                    id = s.skill.Id,
                    name = Names.Clean(s.skill.Name),
                    group = Names.Clean(Db.Get().SkillGroups.TryGet(s.skill.skillGroup)?.Name),
                    interest = s.conditions.Contains(Condition.SkillAptitude),
                    morale_cost = s.skill.GetMoraleExpectation(),
                    // Hra varuje, že by po naučení morálka nestačila a dupliňák by se stresoval.
                    stress_warning = s.conditions.Contains(Condition.StressWarning),
                })
                .ToList();

        /// <summary>Aktuální hodnota veličiny, null když ji dupliňák nemá (bionici nemají kalorie apod.).</summary>
        private static int? Amount(Amount amount, MinionIdentity minion)
        {
            var instance = amount.Lookup(minion);
            return instance == null ? (int?)null : (int)instance.value;
        }

        /// <summary>Hodnota atributu, null když ho dupliňák nemá.</summary>
        private static int? Value(Attribute attribute, MinionIdentity minion)
        {
            var instance = attribute.Lookup(minion);
            return instance == null ? (int?)null : (int)instance.GetTotalValue();
        }
    }
}
