using System.Collections.Generic;

namespace BuildAdvisor.Core.Model
{
    /// <summary>Stav budovy z pohledu hráče.</summary>
    public enum BuildingStatus
    {
        /// <summary>Hra budovu nezná (chyba v návodu, nebo budova z nezapnutého DLC).</summary>
        Unknown,
        NotResearched,
        Available,
    }

    /// <summary>Budova ve snímku: zobrazovaný název a stav.</summary>
    public class BuildingInfo
    {
        public string Name { get; set; }
        public BuildingStatus Status { get; set; }
    }

    /// <summary>
    /// Prvek (materiál) ve snímku, s jednotkami převedenými pro člověka (°C).
    /// Plní ho herní adaptér z ElementLoader, DiscoveredResources a WorldInventory.
    /// </summary>
    public class ElementInfo
    {
        /// <summary>ID prvku ve hře (SimHashes, např. "Water").</summary>
        public string Id { get; set; }

        /// <summary>Zobrazovaný název bez značek odkazů.</summary>
        public string Name { get; set; }

        /// <summary>Tagy prvku (oreTags), proti nim se porovnává kategorie role.</summary>
        public HashSet<string> Tags { get; set; } = new HashSet<string>();

        public MaterialState State { get; set; }

        /// <summary>Tepelná vodivost (W/m/K jako ve hře).</summary>
        public float Conductivity { get; set; }

        /// <summary>Měrné teplo (J/g/K).</summary>
        public float HeatCapacity { get; set; }

        /// <summary>Spodní přechod v °C (tuhnutí, kondenzace); u pevných látek nemá význam.</summary>
        public float LowTempC { get; set; }

        /// <summary>Horní přechod v °C (tání, var).</summary>
        public float HighTempC { get; set; }

        /// <summary>O kolik °C materiál posune teplotu přehřátí budovy (ocel +200, olovo −20; většina 0).</summary>
        public float OverheatModC { get; set; }

        /// <summary>Kg ve skladech a volně ležících (kapaliny a plyny ve světě se nepočítají).</summary>
        public float AvailableKg { get; set; }

        /// <summary>Hráč prvek už objevil.</summary>
        public bool Discovered { get; set; }
    }

    /// <summary>Snímek kolonie, nad kterým rádce počítá. Neměnný během jednoho vyhodnocení.</summary>
    public class ColonySnapshot
    {
        public IReadOnlyList<ElementInfo> Elements { get; set; } = new List<ElementInfo>();

        /// <summary>Budovy podle ID; chybějící ID = <see cref="BuildingStatus.Unknown"/>.</summary>
        public IReadOnlyDictionary<string, BuildingInfo> Buildings { get; set; } = new Dictionary<string, BuildingInfo>();
    }
}
