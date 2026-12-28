namespace PyCPU
{
    /// <summary>
    /// Rozepsaný skript jednoho CPU v editoru: hlídá neuložené změny a konflikt se souborem změněným jinde
    /// (VS Code, knihovna, jiné CPU se stejným skriptem). Čistá logika bez hry, kvůli testům.
    /// </summary>
    public sealed class ScriptDraft
    {
        /// <summary>Text v editoru (řádky oddělené \n).</summary>
        public string Text { get; set; }

        /// <summary>Verze souboru, ze které text vychází.</summary>
        public string Saved { get; private set; }

        /// <summary>Jiná verze souboru, o které musí rozhodnout hráč; null = žádný konflikt.</summary>
        public string External { get; private set; }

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
            Text = Saved = text;
            return true;
        }

        /// <summary>Text se uložil do souboru.</summary>
        public void MarkSaved()
        {
            Saved = Text;
            External = null;
        }

        /// <summary>Zahodí neuložené změny.</summary>
        public void Revert() => Text = Saved;

        /// <summary>Konflikt: nechat text z editoru; příští uložení soubor přepíše.</summary>
        public void KeepMine()
        {
            Saved = External;
            External = null;
        }

        /// <summary>Konflikt: převzít verzi ze souboru, text z editoru se zahodí.</summary>
        public void TakeExternal()
        {
            Text = Saved = External;
            External = null;
        }

        /// <summary>Sjednotí konce řádků (VS Code může ukládat \r\n, textové pole umí jen \n).</summary>
        private static string Normalize(string text) => (text ?? "").Replace("\r\n", "\n");
    }
}
