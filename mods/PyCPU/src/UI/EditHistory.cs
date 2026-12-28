using System.Collections.Generic;

namespace PyCPU
{
    /// <summary>
    /// Kroky zpět a znovu pro editor (IMGUI vlastní historii nemá). Souvislé psaní slova je jeden krok.
    /// Čistá logika bez hry, kvůli testům.
    /// </summary>
    public sealed class EditHistory
    {
        /// <summary>Kolik kroků zpět si editor pamatuje.</summary>
        private const int MaxSteps = 200;

        /// <summary>Text s pozicí kurzoru a druhého konce výběru.</summary>
        public struct State
        {
            /// <summary>Celý text.</summary>
            public string Text;
            /// <summary>Kurzor.</summary>
            public int Cursor;
            /// <summary>Druhý konec výběru.</summary>
            public int Anchor;
            /// <summary>Název z knihovny platný pro tento text (<see cref="ScriptDraft.NewName"/>).</summary>
            public string NewName;
        }

        private readonly List<State> undo = new List<State>();
        private readonly List<State> redo = new List<State>();

        /// <summary>Kde bude kurzor, když hráč píše dál bez přerušení; -1 = další změna je nový krok.</summary>
        private int typingCursor = -1;

        /// <summary>Je co vrátit?</summary>
        public bool CanUndo => undo.Count > 0;

        /// <summary>Zapíše změnu.</summary>
        /// <param name="before">Stav před změnou.</param>
        /// <param name="after">Text po změně.</param>
        public void Record(State before, string after)
        {
            bool oneChar = after.Length == before.Text.Length + 1 && before.Cursor == before.Anchor
                && before.Cursor < after.Length;
            bool continues = oneChar && before.Cursor == typingCursor && !char.IsWhiteSpace(after[before.Cursor]);
            if (!continues)
            {
                undo.Add(before);
                if (undo.Count > MaxSteps)
                    undo.RemoveAt(0);
            }
            typingCursor = oneChar ? before.Cursor + 1 : -1;
            redo.Clear();
        }

        /// <summary>Po uložení zapomene názvy z knihovny: krok zpět už nesmí CPU znovu přejmenovat.</summary>
        public void ForgetNames()
        {
            foreach (List<State> steps in new[] { undo, redo })
                for (int i = 0; i < steps.Count; i++)
                {
                    State state = steps[i];
                    state.NewName = null;
                    steps[i] = state;
                }
        }

        /// <summary>Krok zpět.</summary>
        /// <param name="current">Současný stav (pro krok znovu).</param>
        /// <param name="result">Stav, na který se má editor vrátit.</param>
        /// <returns>False, když není co vrátit.</returns>
        public bool Undo(State current, out State result) => Move(undo, redo, current, out result);

        /// <summary>Krok znovu; parametry jako <see cref="Undo"/>.</summary>
        public bool Redo(State current, out State result) => Move(redo, undo, current, out result);

        /// <summary>Vezme poslední stav z jednoho seznamu a současný odloží do druhého.</summary>
        private bool Move(List<State> from, List<State> to, State current, out State result)
        {
            typingCursor = -1;
            result = current;
            if (from.Count == 0)
                return false;
            result = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(current);
            return true;
        }
    }
}
