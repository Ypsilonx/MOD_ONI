namespace PyCPU
{
    /// <summary>
    /// Rozepsaný skript jednoho CPU v editoru: hlídá neuložené změny a konflikt se souborem změněným jinde
    /// (VS Code, knihovna). Čistá logika bez hry, kvůli testům.
    /// </summary>
    public sealed class ScriptDraft
    {
        /// <summary>Text v editoru (řádky oddělené \n).</summary>
        public string Text { get; private set; }

        /// <summary>Kroky zpět; patří do nich i zahození změn a převzetí verze ze souboru.</summary>
        public EditHistory History { get; } = new EditHistory();

        /// <summary>Verze souboru, ze které text vychází.</summary>
        public string Saved { get; private set; }

        /// <summary>Jiná verze souboru, o které musí rozhodnout hráč; null = žádný konflikt.</summary>
        public string External { get; private set; }

        /// <summary>Text je z knihovny: název, na který se CPU po uložení přejmenuje. Jinak null.</summary>
        public string NewName { get; private set; }

        /// <summary>Text obsahuje neuložené změny.</summary>
        public bool IsDirty => Text != Saved;

        /// <summary>Začne upravovat daný zdroják.</summary>
        public ScriptDraft(string source) => Text = Saved = Normalize(source);

        /// <summary>
        /// Porovná editor s aktuální verzí souboru. Bez rozepsaných změn ji rovnou převezme, jinak ohlásí konflikt
        /// v <see cref="External"/>.
        /// </summary>
        /// <param name="source">Aktuální obsah souboru.</param>
        /// <returns>True, když se text v editoru vyměnil.</returns>
        public bool Sync(string source)
        {
            string text = Normalize(source);
            if (text == Saved || text == Text)
            {
                Saved = text;
                External = null;
                return false;
            }
            if (IsDirty)
            {
                External = text;
                return false;
            }
            Saved = text;
            Change(text);
            NewName = null;
            return true;
        }

        /// <summary>Změní text a zapíše krok zpět.</summary>
        /// <param name="text">Nový text.</param>
        /// <param name="cursor">Kurzor před změnou.</param>
        /// <param name="anchor">Druhý konec výběru před změnou.</param>
        public void Change(string text, int cursor = 0, int anchor = 0)
        {
            if (text == Text)
                return;
            History.Record(new EditHistory.State { Text = Text, Cursor = cursor, Anchor = anchor, NewName = NewName }, text);
            Text = text;
        }

        /// <summary>Nahradí text skriptem z knihovny.</summary>
        /// <param name="name">Název skriptu v knihovně.</param>
        /// <param name="text">Kód.</param>
        public void InsertFromLibrary(string name, string text)
        {
            Change(Normalize(text));
            NewName = name;
        }

        /// <summary>Krok zpět nebo znovu.</summary>
        /// <param name="redo">True = znovu.</param>
        /// <param name="cursor">Kurzor; vrací nový.</param>
        /// <param name="anchor">Druhý konec výběru; vrací nový.</param>
        /// <returns>False, když není co vrátit.</returns>
        public bool Undo(bool redo, ref int cursor, ref int anchor)
        {
            var current = new EditHistory.State { Text = Text, Cursor = cursor, Anchor = anchor, NewName = NewName };
            EditHistory.State state;
            if (!(redo ? History.Redo(current, out state) : History.Undo(current, out state)))
                return false;
            Text = state.Text;
            cursor = state.Cursor;
            anchor = state.Anchor;
            NewName = IsDirty ? state.NewName : null; // vrácené vložení z knihovny vrátí i název
            return true;
        }

        /// <summary>Vrátí text zachráněný z minula jako neuložený.</summary>
        /// <param name="text">Zachráněný text.</param>
        /// <param name="fileChanged">Soubor se od té doby změnil: ohlásit konflikt, ať hráč vybere.</param>
        public void Restore(string text, bool fileChanged)
        {
            Change(Normalize(text));
            if (!fileChanged)
                return;
            External = Saved;
            Saved = null; // neznámý základ: konflikt vydrží, dokud ho hráč nerozhodne
        }

        /// <summary>Text se uložil do souboru.</summary>
        public void MarkSaved()
        {
            Saved = Text;
            External = null;
            NewName = null;
            History.ForgetNames();
        }

        /// <summary>Zahodí neuložené změny.</summary>
        public void Revert()
        {
            if (External != null)
                TakeExternal();
            else
                Change(Saved);
            NewName = null;
        }

        /// <summary>Konflikt: nechat text z editoru; příští uložení soubor přepíše.</summary>
        public void KeepMine()
        {
            Saved = External;
            External = null;
        }

        /// <summary>Konflikt: převzít verzi ze souboru, text z editoru se zahodí.</summary>
        public void TakeExternal()
        {
            Saved = External;
            Change(External);
            External = null;
            NewName = null;
        }

        /// <summary>Sjednotí konce řádků (VS Code může ukládat \r\n, textové pole umí jen \n).</summary>
        private static string Normalize(string text) => (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
    }
}
