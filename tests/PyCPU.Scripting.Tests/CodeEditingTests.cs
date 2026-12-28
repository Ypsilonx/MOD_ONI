using Xunit;

namespace PyCPU.Scripting.Tests
{
    /// <summary>Testy odsazování v editoru ve hře.</summary>
    public class CodeEditingTests
    {
        /// <summary>
        /// Chrání: poškození kódu nebo posunutý kurzor při Tab a Shift+Tab. Znak | v textu je kurzor, [ druhý konec výběru.
        /// </summary>
        [Theory]
        [InlineData("|", false, "    |")]
        [InlineData("  a|b", false, "  a |b")]
        [InlineData("x\nab|", false, "x\nab  |")]
        [InlineData("a[b\n\ncd|\ne", false, "    a[b\n\n    cd|\ne")]
        [InlineData("[ab\n|cd", false, "[    ab\n|cd")]
        [InlineData("      a|", true, "  a|")]
        [InlineData("x\n  |  a\nb", true, "x\n|a\nb")]
        [InlineData("a|b", true, "a|b")]
        [InlineData("|    a\n  b[", true, "|a\nb[")]
        public void Tab_IndentsAndKeepsSelection(string before, bool unindent, string expected)
        {
            string text = before.Replace("|", "").Replace("[", "");
            int cursor = before.Replace("[", "").IndexOf('|');
            int anchor = before.Contains("[") ? before.Replace("|", "").IndexOf('[') : cursor;

            string result = CodeEditing.Tab(text, ref cursor, ref anchor, unindent);

            Assert.Equal(expected.Replace("|", "").Replace("[", ""), result);
            Assert.Equal(expected.Replace("[", "").IndexOf('|'), cursor);
            Assert.Equal(expected.Contains("[") ? expected.Replace("|", "").IndexOf('[') : cursor, anchor);
        }
    }
}
