using System.Collections.Generic;
using System.Linq;
using BuildAdvisor.Core;
using BuildAdvisor.Core.Model;

namespace BuildAdvisor.Colony
{
    // Hra má v globálním namespace vlastní Recipe (recepty výroby); alias uvnitř namespace má přednost.
    using Recipe = BuildAdvisor.Core.Model.Recipe;

    /// <summary>Načtené návody modu. Načítají se při startu a znovu tlačítkem v okně (ladění obsahu).</summary>
    internal static class RecipeStore
    {
        private static string recipesDir;

        /// <summary>Platné návody v pořadí souborů.</summary>
        public static List<Recipe> Recipes { get; private set; } = new List<Recipe>();

        /// <summary>Chyby posledního načtení („soubor: zpráva“).</summary>
        public static List<string> Errors { get; private set; } = new List<string>();

        /// <summary>Načte návody ze složky a výsledek zapíše do Player.log.</summary>
        /// <param name="dir">Složka s *.yaml návody.</param>
        public static void Load(string dir)
        {
            recipesDir = dir;
            Reload();
        }

        /// <summary>Znovu načte návody z poslední složky (úpravy YAML bez restartu hry).</summary>
        public static void Reload()
        {
            var (recipes, errors) = RecipeLoader.LoadAll(recipesDir);
            Recipes = recipes;
            Errors = errors;
            Debug.Log($"{BuildAdvisorMod.LogPrefix} načteno návodů: {recipes.Count}, chyb: {errors.Count}");
            foreach (var e in errors)
                Debug.LogWarning($"{BuildAdvisorMod.LogPrefix} návod: {e}");
        }

        /// <summary>ID všech budov, na které se návody odkazují (pro snímek kolonie).</summary>
        public static IEnumerable<string> AllBuildingIds() =>
            Recipes.SelectMany(r => r.Levels).SelectMany(l => l.Buildings).Select(b => b.BuildingId).Distinct();
    }
}
