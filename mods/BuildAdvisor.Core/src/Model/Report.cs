using System.Collections.Generic;

namespace BuildAdvisor.Core.Model
{
    /// <summary>Jak je na tom hráč s materiálem. Pořadí = priorita při řazení (nejlepší první).</summary>
    public enum Availability
    {
        /// <summary>Pevný materiál v zásobě aspoň v potřebném množství.</summary>
        Enough,

        /// <summary>Kapalina nebo plyn objevený ve světě (množství se nepočítá).</summary>
        InWorld,

        /// <summary>Objeveno, ale v zásobě méně, než role potřebuje.</summary>
        NotEnough,

        NotDiscovered,
    }

    /// <summary>Kandidát na materiál role.</summary>
    public class MaterialChoice
    {
        public ElementInfo Element { get; set; }
        public Availability Availability { get; set; }

        /// <summary>Dá se použít hned (v zásobě dost, nebo kapalina/plyn ve světě).</summary>
        public bool IsUsable => Availability == Availability.Enough || Availability == Availability.InWorld;
    }

    /// <summary>Vyhodnocení jedné role.</summary>
    public class RoleReport
    {
        public MaterialRole Role { get; set; }

        /// <summary>Nejlepší použitelný materiál; null = žádný.</summary>
        public MaterialChoice Best { get; set; }

        /// <summary>Lepší materiál podle cíle role, který zatím použít nejde (tip na vylepšení); null = není.</summary>
        public MaterialChoice BetterOption { get; set; }

        /// <summary>Všichni kandidáti splňující podmínky, seřazení (použitelní první).</summary>
        public List<MaterialChoice> Candidates { get; set; } = new List<MaterialChoice>();
    }

    /// <summary>Vyhodnocení jedné budovy úrovně.</summary>
    public class BuildingReport
    {
        public BuildingSlot Slot { get; set; }

        /// <summary>Zobrazovaný název (z hry; u neznámé budovy její ID).</summary>
        public string Name { get; set; }

        public BuildingStatus Status { get; set; }
    }

    /// <summary>Vyhodnocení jedné úrovně návodu.</summary>
    public class LevelReport
    {
        public RecipeLevel Level { get; set; }
        public List<BuildingReport> Buildings { get; set; } = new List<BuildingReport>();
        public List<RoleReport> Roles { get; set; } = new List<RoleReport>();

        /// <summary>Postup stavby s dosazenými materiály (místo „{role}“ název nejlepšího materiálu).</summary>
        public List<string> Steps { get; set; } = new List<string>();

        /// <summary>Nastavení budov s dosazenými materiály.</summary>
        public List<string> Settings { get; set; } = new List<string>();

        /// <summary>Řešení potíží s dosazenými materiály.</summary>
        public List<string> Troubleshooting { get; set; } = new List<string>();

        /// <summary>Co chybí, česky pro hráče; prázdné = úroveň jde postavit.</summary>
        public List<string> Missing { get; set; } = new List<string>();

        public bool Satisfied => Missing.Count == 0;

        /// <summary>
        /// Úroveň má budovu, kterou tahle hra nezná (jiné DLC, nezapnutý mod nebo překlep v návodu).
        /// Okno takovou úroveň skryje a vypíše ji jen jedním řádkem.
        /// </summary>
        public bool HasUnknownBuilding => Buildings.Exists(b => b.Status == BuildingStatus.Unknown);
    }

    /// <summary>Vyhodnocení celého návodu.</summary>
    public class RecipeReport
    {
        public Recipe Recipe { get; set; }
        public List<LevelReport> Levels { get; set; } = new List<LevelReport>();

        /// <summary>Index nejvyšší úrovně, kterou jde postavit; -1 = žádná.</summary>
        public int HighestSatisfiedLevel { get; set; } = -1;
    }
}
