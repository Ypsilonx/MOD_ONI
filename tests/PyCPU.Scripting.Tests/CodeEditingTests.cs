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

        /// <summary>Chrání: přejmenování CPU podle skriptu z knihovny, jehož vložení hráč vrátil zpět.</summary>
        [Fact]
        public void Draft_UndoneLibraryInsertDoesNotRename()
        {
            var draft = new ScriptDraft("moje");
            draft.InsertFromLibrary("pumpa", "z knihovny");
            Assert.Equal("pumpa", draft.NewName);
            int cursor = 0, anchor = 0;
            draft.Undo(false, ref cursor, ref anchor);
            Assert.Null(draft.NewName);
            Assert.Equal("moje", draft.Text);

            // Totéž, když byl text rozepsaný už před vložením; Ctrl+Y vložení i s názvem vrátí.
            draft.Change("rozepsané");
            draft.InsertFromLibrary("pumpa", "z knihovny");
            draft.Undo(false, ref cursor, ref anchor);
            Assert.Null(draft.NewName);
            draft.Undo(true, ref cursor, ref anchor);
            Assert.Equal("pumpa", draft.NewName);

            // Hráč dal v konfliktu přednost verzi ze souboru, ta s knihovnou nesouvisí.
            draft.Sync("z VS Code");
            draft.TakeExternal();
            Assert.Null(draft.NewName);

            // Po uložení už krok zpět název nevrací, hráč mohl CPU mezitím přejmenovat sám.
            draft.InsertFromLibrary("pumpa", "z knihovny");
            draft.Change("z knihovny, upraveno");
            draft.MarkSaved();
            draft.Undo(false, ref cursor, ref anchor);
            Assert.Equal("z knihovny", draft.Text);
            Assert.Null(draft.NewName);
        }

        /// <summary>Chrání: špatné odsazení po Enteru a ztrátu textu za kurzorem.</summary>
        [Theory]
        [InlineData("def f():", 8, 8, "def f():\n    ", 13)]
        [InlineData("    a = 1", 9, 9, "    a = 1\n    ", 14)]
        [InlineData("  # pozn:", 9, 9, "  # pozn:\n  ", 12)]
        [InlineData("  abc", 3, 4, "  a\n  c", 6)]
        [InlineData("", 0, 0, "\n", 1)]
        public void NewLine_KeepsIndent(string text, int cursor, int anchor, string expected, int expectedCursor)
        {
            Assert.Equal(expected, CodeEditing.NewLine(text, ref cursor, ref anchor));
            Assert.Equal(expectedCursor, cursor);
            Assert.Equal(expectedCursor, anchor);
        }

        /// <summary>Chrání: Ctrl+Z, které vrátí jiný text; slovo je jeden krok a vrátit jde i zahození změn.</summary>
        [Fact]
        public void Undo_ReturnsWordsAndRevert()
        {
            var draft = new ScriptDraft("");
            foreach (string text in new[] { "a", "ab", "ab ", "ab c", "ab cd" })
                draft.Change(text, text.Length - 1, text.Length - 1);
            draft.Revert();
            Assert.Equal("", draft.Text);

            int cursor = 0, anchor = 0;
            Assert.True(draft.Undo(false, ref cursor, ref anchor));
            Assert.Equal("ab cd", draft.Text);
            Assert.True(draft.Undo(false, ref cursor, ref anchor));
            Assert.Equal("ab", draft.Text);
            Assert.Equal(2, cursor);
            Assert.True(draft.Undo(true, ref cursor, ref anchor));
            Assert.Equal("ab cd", draft.Text);
            Assert.True(draft.Undo(false, ref cursor, ref anchor));
            Assert.True(draft.Undo(false, ref cursor, ref anchor));
            Assert.Equal("", draft.Text);
            Assert.False(draft.Undo(false, ref cursor, ref anchor));
        }

        /// <summary>Chrání: tiché přepsání souboru změněného ve VS Code textem zachráněným z minulé hry.</summary>
        [Fact]
        public void Draft_RestoredOverChangedFileIsConflict()
        {
            var draft = new ScriptDraft("nové");
            draft.Restore("rozepsané", fileChanged: true);
            Assert.False(draft.Sync("nové"));
            Assert.Equal("nové", draft.External);
            Assert.Equal("rozepsané", draft.Text);
            draft.Revert();
            Assert.Equal("nové", draft.Text);
            Assert.False(draft.IsDirty);
        }

        /// <summary>Chrání: ztrátu rozepsaného textu, když se soubor změní ve VS Code, a falešný konflikt po uložení.</summary>
        [Fact]
        public void Draft_NeverLosesUnsavedText()
        {
            var draft = new ScriptDraft("a\r\n");
            Assert.True(draft.Sync("b"));   // nic rozepsaného: převzít
            draft.Change("moje");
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
