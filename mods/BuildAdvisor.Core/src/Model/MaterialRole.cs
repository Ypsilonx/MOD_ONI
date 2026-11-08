namespace BuildAdvisor.Core.Model
{
    /// <summary>Skupenství, které role vyžaduje.</summary>
    public enum MaterialState
    {
        Any,
        Solid,
        Liquid,
        Gas,
    }

    /// <summary>Podle čeho se vybírá nejlepší materiál mezi těmi, které splňují podmínky.</summary>
    public enum RoleGoal
    {
        /// <summary>Na pořadí nezáleží (stačí splnit podmínky).</summary>
        None,

        /// <summary>Co nejnižší tepelná vodivost (izolace).</summary>
        MinConductivity,

        /// <summary>Co nejvyšší tepelná vodivost (výměník, radiátor).</summary>
        MaxConductivity,

        /// <summary>Co nejvyšší měrné teplo (chladivo).</summary>
        MaxHeatCapacity,

        /// <summary>Co nejvyšší posun teploty přehřátí budovy (aquatuner, turbína; ocel +200 °C).</summary>
        MaxOverheat,
    }

    /// <summary>
    /// Role materiálu v návodu: požadavky místo konkrétního materiálu. Konkrétní materiál dosadí
    /// rádce z vlastností prvků ve hře a ze zásob kolonie.
    /// </summary>
    public class MaterialRole
    {
        /// <summary>ID role v rámci úrovně (odkazují na ni budovy).</summary>
        public string Id { get; set; }

        /// <summary>Název pro hráče (např. „Izolace stěn“).</summary>
        public string Name { get; set; }

        /// <summary>
        /// Tag kategorie materiálu ve hře (např. "Metal", "RefinedMetal", "BuildableRaw"), nebo ID konkrétního
        /// prvku (např. "ChlorineGas"); null = libovolná.
        /// </summary>
        public string Category { get; set; }

        /// <summary>Požadované skupenství.</summary>
        public MaterialState State { get; set; } = MaterialState.Any;

        /// <summary>Kritérium výběru nejlepšího materiálu.</summary>
        public RoleGoal Goal { get; set; } = RoleGoal.None;

        /// <summary>Horní přechod (tání pevné látky, var kapaliny) musí být aspoň tolik °C.</summary>
        public float? MinHighTempC { get; set; }

        /// <summary>Spodní přechod (tuhnutí kapaliny, kondenzace plynu) musí být nejvýš tolik °C.</summary>
        public float? MaxLowTempC { get; set; }

        /// <summary>Kolik kg je potřeba (pro hlášení „máš dost / málo“); 0 = neurčeno.</summary>
        public float MinKg { get; set; }
    }
}
