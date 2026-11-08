using System.Collections.Generic;
using System.Linq;
using BuildAdvisor.Core;
using Xunit;

namespace BuildAdvisor.Core.Tests
{
    /// <summary>Rozdělení schématu na text a ikony budov.</summary>
    public class SchemaLayoutTests
    {
        private static (int w, int h, bool tile)? Size(string id)
        {
            switch (id)
            {
                case "Turbine": return (5, 3, false);
                case "Gen": return (3, 3, false);
                case "Tile": return (1, 1, true);
                case "Pump": return (2, 2, false);
                default: return null;
            }
        }

        [Fact]
        public void TwoBuildingsSideBySide_SplitBySize()
        {
            var schema = new[] { "GGGGGG", "GGGGGG", "GGGGGG" };
            var layout = SchemaLayout.Build(schema, new Dictionary<string, string> { ["G"] = "Gen" }, Size);

            Assert.Equal(2, layout.Icons.Count);
            Assert.Equal(new[] { 0, 3 }, layout.Icons.Select(i => i.Col).OrderBy(c => c));
            Assert.All(layout.Lines, l => Assert.Equal("      ", l));
        }

        [Fact]
        public void WallFrame_IsTilesPerCell_TextStays()
        {
            var schema = new[] { "WWW", "W x", "WWW" };
            var layout = SchemaLayout.Build(schema, new Dictionary<string, string> { ["W"] = "Tile" }, Size);

            Assert.Equal(7, layout.Icons.Count);
            Assert.All(layout.Icons, i => Assert.True(i.IsTile));
            Assert.Equal("  x", layout.Lines[1]);
        }

        [Fact]
        public void ShapeNotMatchingSize_OneIconOverWholeArea()
        {
            var schema = new[] { "  P  " };
            var layout = SchemaLayout.Build(schema, new Dictionary<string, string> { ["P"] = "Pump" }, Size);

            var icon = Assert.Single(layout.Icons);
            Assert.Equal((2, 0, 1, 1), (icon.Col, icon.Row, icon.Width, icon.Height));
        }

        [Fact]
        public void UnknownBuilding_StaysAsText()
        {
            var schema = new[] { "[X]" };
            var layout = SchemaLayout.Build(schema, new Dictionary<string, string> { ["X"] = "Nope" }, Size);

            Assert.Empty(layout.Icons);
            Assert.Equal("[X]", layout.Lines[0]);
        }
    }
}
