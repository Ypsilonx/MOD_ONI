using Xunit;

namespace PyCPU.Scripting.Tests
{
    /// <summary>Testy logiky editoru ve hře: odsazování, řádek chyby, neuložený text.</summary>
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

        /// <summary>Chrání: zvýraznění špatného řádku; platí řádek, kde chyba vznikla, ne odkud se funkce volala.</summary>
        [Fact]
        public void ErrorLine_IsDeepestLineOfRealError()
        {
            var backend = new PythonBackend();
            IScriptInstance script = backend.Load("můj skript", "def f():\n    raise ValueError('x')\n\ndef tick(io, storage):\n    f()\n", null);
            script.Tick(new int[4], new int[4]);
            Assert.Equal(2, CodeEditing.ErrorLine(script.Error));
            Assert.Equal(3, CodeEditing.ErrorLine(backend.Load("t", "x = 1\n\nif x\n", null).Error));
            Assert.Equal(0, CodeEditing.ErrorLine("Skript nemá funkci tick(io, storage)."));
            Assert.Equal(4, CodeEditing.LineStart("ab\n\ncd", 3));
            Assert.Equal(-1, CodeEditing.LineStart("ab", 2));
        }

        /// <summary>Chrání: znak, který by v obarveném kódu chyběl nebo se posunul, a barvu komentáře uvnitř textu.</summary>
        [Fact]
        public void Highlighter_KeepsEveryCharacterInPlace()
        {
            const string code = "def f(x):  # text 'a'\n\treturn x<0x1F or \"# ne\" + str(1.5)\ns = '''a\nb'''\nč = \"neukončený\n";
            string[] layers = PythonHighlighter.Split(code);
            for (int i = 0; i < code.Length; i++)
            {
                int hits = 0;
                foreach (string layer in layers)
                    if (layer != null && !char.IsWhiteSpace(layer[i]))
                    {
                        Assert.Equal(code[i], layer[i]);
                        hits++;
                    }
                Assert.Equal(char.IsWhiteSpace(code[i]) ? 0 : 1, hits);
            }

            string Words(CodeKind kind) => string.Join(" ",
                layers[(int)kind].Split(new[] { ' ', '\n', '\t' }, System.StringSplitOptions.RemoveEmptyEntries));
            Assert.Equal("# text 'a'", Words(CodeKind.Comment));
            Assert.Equal("\"# ne\" '''a b''' \"neukončený", Words(CodeKind.String));
            Assert.Equal("def or", Words(CodeKind.Keyword));
            Assert.Equal("return", Words(CodeKind.Control));
            Assert.Equal("f", Words(CodeKind.Function));
            Assert.Equal("str", Words(CodeKind.Type));
            Assert.Equal("0x1F 1.5", Words(CodeKind.Number));
            Assert.Equal("x x s č", Words(CodeKind.Variable));
        }

        /// <summary>Chrání: jinou hodnotu ručního vstupu, než hráč napsal, a pád na rozepsaném čísle.</summary>
        [Theory]
        [InlineData("", true, null)]
        [InlineData(" 12 ", true, 12)]
        [InlineData("-1", true, -1)]
        [InlineData("4294967295", true, -1)]
        [InlineData("0xFF", true, 255)]
        [InlineData("0b101", true, 5)]
        [InlineData("0x", false, null)]
        [InlineData("0b12", false, null)]
        [InlineData("4294967296", false, null)]
        [InlineData("1.5", false, null)]
        public void PinValue_ParsesManualInput(string text, bool valid, int? expected)
        {
            Assert.Equal(valid, PinValue.TryParse(text, out int? value));
            Assert.Equal(expected, value);
        }

        /// <summary>Chrání: ztrátu rozepsaného textu, když se soubor změní ve VS Code, a falešný konflikt po uložení.</summary>
        [Fact]
        public void Draft_NeverLosesUnsavedText()
        {
            var draft = new ScriptDraft("a\r\n");
            Assert.True(draft.Sync("b"));   // nic rozepsaného: převzít
            draft.Text = "moje";
            Assert.False(draft.Sync("c"));  // rozepsáno: jen ohlásit
            Assert.Equal("moje", draft.Text);
            Assert.Equal("c", draft.External);

            draft.KeepMine();
            Assert.False(draft.Sync("c"));  // o stejné verzi se neptat znovu
            Assert.Null(draft.External);
            Assert.True(draft.IsDirty);
            draft.MarkSaved();
            Assert.False(draft.Sync("moje\r\n".TrimEnd()));
            Assert.False(draft.IsDirty);
        }
    }
}
