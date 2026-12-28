using System;
using System.Text;
using System.Text.RegularExpressions;

namespace PyCPU
{
    /// <summary>Úpravy textu v editoru, které IMGUI neumí. Čistá logika bez hry, kvůli testům.</summary>
    public static class CodeEditing
    {
        /// <summary>Počet mezer jednoho odsazení (zvyklost Pythonu).</summary>
        public const int IndentSize = 4;

        /// <summary>
        /// Klávesa Tab: bez výběru doplní mezery k dalšímu násobku odsazení, s výběrem odsadí všechny jeho řádky.
        /// Shift+Tab odsazení řádků ubere.
        /// </summary>
        /// <param name="text">Celý kód, řádky oddělené \n.</param>
        /// <param name="cursor">Pozice kurzoru; vrací novou.</param>
        /// <param name="anchor">Druhý konec výběru (bez výběru stejný jako kurzor); vrací nový.</param>
        /// <param name="unindent">True = Shift+Tab.</param>
        /// <returns>Upravený kód.</returns>
        public static string Tab(string text, ref int cursor, ref int anchor, bool unindent)
        {
            int from = Math.Min(cursor, anchor);
            int to = Math.Max(cursor, anchor);
            int lineStart = from == 0 ? 0 : text.LastIndexOf('\n', from - 1) + 1;
            if (from == to && !unindent)
            {
                int count = IndentSize - (from - lineStart) % IndentSize;
                cursor = anchor = from + count;
                return text.Insert(from, new string(' ', count));
            }

            // Výběr končící hned za koncem řádku další řádek nezahrnuje.
            int last = to > from && text[to - 1] == '\n' ? to - 1 : to;
            int newCursor = cursor, newAnchor = anchor;
            var result = new StringBuilder(text, 0, lineStart, text.Length + 64);
            int pos = lineStart;
            while (true)
            {
                int end = text.IndexOf('\n', pos);
                if (end < 0)
                    end = text.Length;
                int delta = 0;
                if (!unindent && end > pos)
                    delta = IndentSize;
                while (unindent && -delta < IndentSize && pos - delta < end && text[pos - delta] == ' ')
                    delta--;
                if (delta > 0)
                    result.Append(' ', delta);
                int removed = Math.Max(0, -delta);
                result.Append(text, pos + removed, end - pos - removed);
                newCursor += Shift(cursor, pos, delta);
                newAnchor += Shift(anchor, pos, delta);
                if (end >= last)
                {
                    result.Append(text, end, text.Length - end);
                    break;
                }
                result.Append('\n');
                pos = end + 1;
            }
            cursor = newCursor;
            anchor = newAnchor;
            return result.ToString();
        }

        /// <summary>
        /// Klávesa Enter: nový řádek se stejným odsazením, po dvojtečce o jednu úroveň větším. Nahradí výběr.
        /// </summary>
        /// <param name="text">Celý kód.</param>
        /// <param name="cursor">Kurzor; vrací nový.</param>
        /// <param name="anchor">Druhý konec výběru; vrací nový.</param>
        /// <returns>Upravený kód.</returns>
        public static string NewLine(string text, ref int cursor, ref int anchor)
        {
            int from = Math.Min(cursor, anchor);
            int to = Math.Max(cursor, anchor);
            int lineStart = from == 0 ? 0 : text.LastIndexOf('\n', from - 1) + 1;
            string line = text.Substring(lineStart, from - lineStart);
            string body = line.TrimStart(' ');
            int indent = line.Length - body.Length;
            if (!body.StartsWith("#") && body.TrimEnd().EndsWith(":"))
                indent += IndentSize;
            cursor = anchor = from + 1 + indent;
            return text.Substring(0, from) + "\n" + new string(' ', indent) + text.Substring(to);
        }

        /// <summary>Řádek v chybě Pythonu, např. <c>File "pumpa.py", line 12, in tick</c>.</summary>
        private static readonly Regex ErrorLinePattern = new Regex(@"^\s*File "".*"", line (\d+)", RegexOptions.Multiline | RegexOptions.RightToLeft);

        /// <summary>Číslo řádku (od 1), na kterém chyba vznikla: poslední řádek tracebacku. Bez řádku vrátí 0.</summary>
        public static int ErrorLine(string error)
        {
            Match match = ErrorLinePattern.Match(error ?? "");
            return match.Success ? int.Parse(match.Groups[1].Value) : 0;
        }

        /// <summary>Index začátku řádku v textu.</summary>
        /// <param name="text">Text s řádky oddělenými \n.</param>
        /// <param name="line">Číslo řádku od 1.</param>
        /// <returns>Index, nebo -1, když takový řádek není.</returns>
        public static int LineStart(string text, int line)
        {
            if (line < 1)
                return -1;
            int start = 0;
            for (int i = 1; i < line; i++)
            {
                start = text.IndexOf('\n', start) + 1;
                if (start == 0)
                    return -1;
            }
            return start;
        }

        /// <summary>O kolik se posune pozice v textu, když se na začátku řádku přidá nebo ubere odsazení.</summary>
        private static int Shift(int position, int lineStart, int delta) =>
            position <= lineStart ? 0 : Math.Max(delta, lineStart - position);
    }
}
