using System;
using System.IO;
using BuildAdvisor.Core;
using Xunit;

namespace BuildAdvisor.Core.Tests
{
    /// <summary>Návody přibalené k modu (mods/BuildAdvisor/mod/recipes) se musí načíst bez chyb.</summary>
    public class ShippedRecipesTests
    {
        [Fact]
        public void AllShippedRecipes_LoadWithoutErrors()
        {
            var (recipes, errors) = RecipeLoader.LoadAll(Path.Combine(AppContext.BaseDirectory, "recipes"));

            Assert.Empty(errors);
            Assert.NotEmpty(recipes);
        }
    }
}
