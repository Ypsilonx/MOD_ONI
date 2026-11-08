using System.Collections.Generic;

namespace BuildAdvisor.Core.Model
{
    // Model návodu tak, jak se načítá z YAML (klíče camelCase, např. "minHighTempC").
    // Vlastnosti, ne pole: YamlDotNet ve hře veřejná pole neplní.

    /// <summary>Návod na jedno technické řešení (např. parní místnost) s úrovněmi od nejjednodušší.</summary>
    public class Recipe
    {
        /// <summary>Jednoznačné ID návodu (napříč soubory).</summary>
        public string Id { get; set; }

        /// <summary>Název v seznamu návodů.</summary>
        public string Name { get; set; }

        /// <summary>Jaký problém řešení řeší.</summary>
        public string Problem { get; set; }

        /// <summary>Proč to funguje (fyzika hry).</summary>
        public string Principle { get; set; }

        /// <summary>Co se typicky pokazí.</summary>
        public List<string> Pitfalls { get; set; } = new List<string>();

        /// <summary>Odkazy na zdroje (wiki, komunita).</summary>
        public List<string> Sources { get; set; } = new List<string>();

        /// <summary>Úrovně od nejjednodušší (index 0) po nejlepší.</summary>
        public List<RecipeLevel> Levels { get; set; } = new List<RecipeLevel>();
    }

    /// <summary>Jedna úroveň návodu: budovy, role materiálů a schéma.</summary>
    public class RecipeLevel
    {
        /// <summary>Název úrovně (např. „Chlazení vodou“).</summary>
        public string Name { get; set; }

        /// <summary>Doplňující poznámka, čím se úroveň liší od předchozí.</summary>
        public string Note { get; set; }

        /// <summary>Budovy, které úroveň potřebuje.</summary>
        public List<BuildingSlot> Buildings { get; set; } = new List<BuildingSlot>();

        /// <summary>Role materiálů (izolace, chladivo…), na které se budovy odkazují.</summary>
        public List<MaterialRole> Roles { get; set; } = new List<MaterialRole>();

        /// <summary>Postup stavby krok za krokem, v pořadí (v okně rozbalovací, číslovaný).</summary>
        public List<string> Steps { get; set; } = new List<string>();

        /// <summary>Co nastavit v budovách, stručně „Budova: hodnota“ (v okně vždy vidět).</summary>
        public List<string> Settings { get; set; } = new List<string>();

        /// <summary>Řešení potíží „příznak → příčina → co udělat“ (v okně rozbalovací).</summary>
        public List<string> Troubleshooting { get; set; } = new List<string>();

        /// <summary>Schéma rozmístění: řádky mřížky, znaky vysvětluje <see cref="Legend"/>.</summary>
        public List<string> Schema { get; set; } = new List<string>();

        /// <summary>Legenda schématu: znak → popis.</summary>
        public Dictionary<string, string> Legend { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Ikony ve schématu: znak (jeden) → ID budovy. Okno znak nahradí ikonou budovy ze hry,
        /// souvislou plochu stejných znaků rozdělí podle velikosti budovy.
        /// </summary>
        public Dictionary<string, string> Icons { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>Budova potřebná v úrovni návodu.</summary>
    public class BuildingSlot
    {
        /// <summary>ID budovy ve hře (prefab ID, např. "LiquidConditioner").</summary>
        public string BuildingId { get; set; }

        /// <summary>Počet kusů.</summary>
        public int Count { get; set; } = 1;

        /// <summary>Role materiálu, ze kterého budovu stavět; null = materiál nerozhoduje.</summary>
        public string RoleId { get; set; }
    }
}
