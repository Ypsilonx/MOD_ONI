using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniBridge.Plans
{
    /// <summary>Stav políčka nebo položky plánu. Pořadí je od nejhoršího, souhrn položky bere minimum.</summary>
    internal enum ItemState
    {
        /// <summary>Překáží něco, co samo nezmizí: zbourat, nebo změnit plán.</summary>
        Conflict,
        /// <summary>Teď to postavit nejde, ale vyřeší to dřívější krok nebo čas (podlaha, výzkum…).</summary>
        Blocked,
        /// <summary>Hra by stavbu teď dovolila (u kopání: je co kopat).</summary>
        Ready,
        /// <summary>Stavba je zadaná, dupliňáci ji ještě nedokončili.</summary>
        Ordered,
        /// <summary>Hotovo.</summary>
        Done,
    }

    /// <summary>Co se má s položkou udělat.</summary>
    internal enum ItemAction
    {
        Build,
        Dig,
        /// <summary>Jen označené místo, bez sledování stavu.</summary>
        Mark,
    }

    /// <summary>Jedno místo položky: kotevní políčko budovy (řada trubek má míst víc) nebo políčko plochy.</summary>
    internal sealed class PlanSpot
    {
        public int Cell;
        public ItemState State;
        /// <summary>Proč to teď nejde; jen u <see cref="ItemState.Blocked"/> a <see cref="ItemState.Conflict"/>.</summary>
        public string Reason;
        /// <summary>Obsazená plocha v políčkách mapy.</summary>
        public int X, Y, Width, Height;
    }

    /// <summary>Položka kroku: budova, řada stejných jednopolíčkových budov, plocha k vykopání nebo označení.</summary>
    internal sealed class PlanItem
    {
        public ItemAction Action;
        /// <summary>Budova; null u kopání a označení.</summary>
        public BuildingDef Def;
        public Orientation Orientation;
        public string Name;
        public string Note;
        public List<PlanSpot> Spots = new List<PlanSpot>();

        /// <summary>Počet hotových míst.</summary>
        public int DoneCount => Spots.Count(s => s.State == ItemState.Done);

        /// <summary>Souhrn míst: hotovo až je hotové všechno, jinak nejhorší z nedokončených.</summary>
        public ItemState State => Spots.Min(s => s.State);

        /// <summary>První důvod, proč položka teď nejde.</summary>
        public string Reason => Spots.FirstOrDefault(s => s.State == State && s.Reason != null)?.Reason;
    }

    /// <summary>Krok plánu, který hráč staví najednou.</summary>
    internal sealed class PlanStep
    {
        public string Title;
        public string Text;
        public List<PlanItem> Items = new List<PlanItem>();

        /// <summary>Překáží něčemu v kroku cizí stavba?</summary>
        public bool HasConflict => Items.Any(i => i.State == ItemState.Conflict);

        /// <summary>Je hotové všechno kromě pouhých označení?</summary>
        public bool IsDone => Items.All(i => i.Action == ItemAction.Mark || i.State == ItemState.Done);
    }

    /// <summary>Plán stavby po krocích zobrazený ve hře. Nic nestaví.</summary>
    internal sealed class BuildPlan
    {
        public string Title;
        public int WorldId;
        /// <summary>Zadání, ze kterého plán vznikl; to se ukládá.</summary>
        public JObject Source;
        public List<PlanStep> Steps = new List<PlanStep>();
        /// <summary>Co Claude při návrhu ověřil (přístup, místnost, teplo…), pro hráče.</summary>
        public List<string> Checks = new List<string>();
        /// <summary>Index kroku, na kterém hráč je.</summary>
        public int Current;

        public PlanStep CurrentStep => Steps[Current];
    }
}
