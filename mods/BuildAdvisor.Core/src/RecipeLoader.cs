using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BuildAdvisor.Core.Model;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace BuildAdvisor.Core
{
    /// <summary>
    /// Načítá návody z YAML souborů. Vadný soubor nebo návod se přeskočí a vrátí se jako chyba,
    /// nikdy nespadne celé načtení (obsah píše člověk, překlep nesmí shodit mod).
    /// </summary>
    public static class RecipeLoader
    {
        /// <summary>Načte všechny návody (*.yaml) ze složky, abecedně podle názvu souboru.</summary>
        /// <param name="dir">Složka s návody.</param>
        /// <returns>Platné návody a seznam chyb ve tvaru „soubor: zpráva“.</returns>
        public static (List<Recipe> recipes, List<string> errors) LoadAll(string dir)
        {
            var recipes = new List<Recipe>();
            var errors = new List<string>();
            if (!Directory.Exists(dir))
            {
                errors.Add($"{dir}: složka s návody neexistuje");
                return (recipes, errors);
            }

            foreach (var path in Directory.GetFiles(dir, "*.yaml").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                string file = Path.GetFileName(path);
                var recipe = Parse(File.ReadAllText(path), file, errors);
                if (recipe == null)
                    continue;
                if (recipes.Any(r => r.Id == recipe.Id))
                {
                    errors.Add($"{file}: návod s id '{recipe.Id}' už existuje, přeskočen");
                    continue;
                }
                recipes.Add(recipe);
            }
            return (recipes, errors);
        }

        /// <summary>Načte a zkontroluje jeden návod.</summary>
        /// <param name="yaml">Obsah souboru.</param>
        /// <param name="file">Název souboru pro chybové zprávy.</param>
        /// <param name="errors">Sem se přidají chyby.</param>
        /// <returns>Návod, nebo null, když je nepoužitelný.</returns>
        public static Recipe Parse(string yaml, string file, List<string> errors)
        {
            Recipe recipe;
            try
            {
                recipe = new DeserializerBuilder()
                    .WithNamingConvention(new CamelCaseNamingConvention())
                    .Build()
                    .Deserialize<Recipe>(yaml);
            }
            catch (Exception ex)
            {
                // YamlException nese pozici v souboru, vnitřní výjimka konkrétní důvod (neznámý klíč, typ…).
                string reason = ex.InnerException != null ? $"{ex.Message} {ex.InnerException.Message}" : ex.Message;
                errors.Add($"{file}: chyba YAML: {reason}");
                return null;
            }

            if (recipe == null)
            {
                errors.Add($"{file}: soubor je prázdný");
                return null;
            }

            var problems = Validate(recipe);
            foreach (var p in problems)
                errors.Add($"{file}: {p}");
            return problems.Count == 0 ? recipe : null;
        }

        /// <summary>Kontrola povinných polí a odkazů na role. Vrací seznam problémů (prázdný = v pořádku).</summary>
        private static List<string> Validate(Recipe recipe)
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(recipe.Id))
                problems.Add("chybí 'id'");
            if (string.IsNullOrWhiteSpace(recipe.Name))
                problems.Add("chybí 'name'");
            if (recipe.Levels.Count == 0)
                problems.Add("návod nemá žádnou úroveň ('levels')");

            for (int i = 0; i < recipe.Levels.Count; i++)
            {
                var level = recipe.Levels[i];
                string where = $"úroveň {i + 1}";
                if (string.IsNullOrWhiteSpace(level.Name))
                    problems.Add($"{where}: chybí 'name'");

                var roleIds = new HashSet<string>();
                foreach (var role in level.Roles)
                {
                    if (string.IsNullOrWhiteSpace(role.Id))
                        problems.Add($"{where}: role bez 'id'");
                    else if (!roleIds.Add(role.Id))
                        problems.Add($"{where}: role '{role.Id}' je uvedená dvakrát");
                }

                foreach (var b in level.Buildings)
                {
                    if (string.IsNullOrWhiteSpace(b.BuildingId))
                        problems.Add($"{where}: budova bez 'buildingId'");
                    if (b.RoleId != null && !roleIds.Contains(b.RoleId))
                        problems.Add($"{where}: budova '{b.BuildingId}' odkazuje na neznámou roli '{b.RoleId}'");
                }

                foreach (var text in level.Steps.Concat(level.Settings).Concat(level.Troubleshooting))
                    foreach (System.Text.RegularExpressions.Match m in RecipeEvaluator.RolePlaceholder.Matches(text))
                        if (!roleIds.Contains(m.Groups[1].Value))
                            problems.Add($"{where}: text odkazuje na neznámou roli '{m.Value}'");
            }
            return problems;
        }
    }
}
