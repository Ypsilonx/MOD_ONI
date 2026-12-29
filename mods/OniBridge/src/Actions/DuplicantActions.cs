using System.Linq;
using Newtonsoft.Json.Linq;
using OniBridge.Queries;
using Condition = MinionResume.SkillMasteryConditions;

namespace OniBridge.Actions
{
    /// <summary>Zásahy do dupliňáků: naučit dovednost, změnit prioritu práce.</summary>
    internal static class DuplicantActions
    {
        /// <summary>learn_skill: utratí bod za dovednost, stejné podmínky jako obrazovka dovedností.</summary>
        /// <param name="args">duplicant, skill_id.</param>
        public static object LearnSkill(JObject args)
        {
            ActionGate.Require();
            var minion = Find(Args.Text(args, "duplicant"));
            string id = Args.Text(args, "skill_id");
            var skill = Db.Get().Skills.TryGet(id);
            if (skill == null || skill.deprecated || !Game.IsCorrectDlcActiveForCurrentSave(skill)
                || (skill.requiredDuplicantModel != null && minion.model != skill.requiredDuplicantModel))
                throw new BridgeException($"Dovednost '{id}' neexistuje nebo není pro tohoto dupliňáka.");

            var resume = minion.GetComponent<MinionResume>();
            string name = Names.Clean(minion.GetProperName());
            if (resume.HasMasteredSkill(id))
                throw new BridgeException($"{name} už dovednost {Names.Clean(skill.Name)} má.");
            var conditions = resume.GetSkillMasteryConditions(id);
            if (!resume.CanMasterSkill(conditions))
                throw new BridgeException($"{name} se dovednost {Names.Clean(skill.Name)} teď nenaučí: "
                    + string.Join(", ", conditions.Where(c => c != Condition.SkillAptitude && c != Condition.StressWarning).Select(Explain)) + ".");

            resume.MasterSkill(id);
            ActionGate.Log($"{name} se naučil(a) {id}");
            return new
            {
                duplicant = name,
                learned = Names.Clean(skill.Name),
                stress_warning = conditions.Contains(Condition.StressWarning),
                free_skill_points = resume.AvailableSkillpoints,
            };
        }

        /// <summary>set_job_priority: osobní priorita druhu práce.</summary>
        /// <param name="args">duplicant, job_id, priority 0–5 (0 = zakázat).</param>
        public static object SetJobPriority(JObject args)
        {
            ActionGate.Require();
            var minion = Find(Args.Text(args, "duplicant"));
            string id = Args.Text(args, "job_id");
            int priority = Args.Int(args, "priority");
            if (priority < 0 || priority > 5)
                throw new BridgeException("Priorita musí být 0 až 5.");
            var group = Db.Get().ChoreGroups.TryGet(id);
            if (group == null || !group.userPrioritizable)
                throw new BridgeException($"Neznámá práce '{id}'.");
            var consumer = minion.GetComponent<ChoreConsumer>();
            string name = Names.Clean(minion.GetProperName());
            if (consumer.IsChoreGroupDisabled(group))
                throw new BridgeException($"{name} práci {Names.Clean(group.Name)} kvůli své vlastnosti nedělá.");

            int before = consumer.IsPermittedByUser(group) ? consumer.GetPersonalPriority(group) : 0;
            consumer.SetPersonalPriority(group, priority);
            ActionGate.Log($"{name}: priorita {id} {before} → {priority}");
            return new { duplicant = name, job = Names.Clean(group.Name), before, after = priority };
        }

        /// <summary>Najde živého dupliňáka podle jména.</summary>
        public static MinionIdentity Find(string name)
        {
            var found = Components.LiveMinionIdentities.Items
                .Where(m => string.Equals(Names.Clean(m.GetProperName()), name, System.StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 1)
                return found[0];
            throw new BridgeException(found.Count == 0 ? $"Dupliňák '{name}' v kolonii není." : $"Jméno '{name}' má víc dupliňáků.");
        }

        private static string Explain(Condition condition)
        {
            switch (condition)
            {
                case Condition.UnableToLearn: return "brání mu vlastnost";
                case Condition.NeedsSkillPoints: return "chybí volný bod";
                case Condition.MissingPreviousSkill: return "chybí předchozí dovednost";
                default: return condition.ToString();
            }
        }
    }
}
