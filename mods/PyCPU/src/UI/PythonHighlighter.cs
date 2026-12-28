using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PyCPU
{
    /// <summary>Druh části kódu; každý má v editoru svou barvu.</summary>
    public enum CodeKind
    {
        /// <summary>Operátory, závorky a vše nerozpoznané.</summary>
        Plain,
        /// <summary>Řízení běhu: if, for, return, import…</summary>
        Control,
        /// <summary>Ostatní klíčová slova: def, class, and, True, None…</summary>
        Keyword,
        /// <summary>Definovaná nebo volaná funkce.</summary>
        Function,
        /// <summary>Vestavěný typ a název třídy.</summary>
        Type,
        /// <summary>Proměnná.</summary>
        Variable,
        /// <summary>Text v uvozovkách.</summary>
        String,
        /// <summary>Číslo.</summary>
        Number,
        /// <summary>Komentář.</summary>
        Comment,
    }

    /// <summary>
    /// Rozdělí kód v Pythonu na vrstvy podle barvy. Vrstva je celý text, ve kterém jsou cizí znaky nahrazené mezerami:
    /// v neproporcionálním písmu se vrstvy nakreslené přes sebe přesně kryjí. Formátovací značky Unity použít nejdou,
    /// protože by se pletly se znaky &lt; a &gt; v kódu. Čistá logika bez hry, kvůli testům.
    /// </summary>
    public static class PythonHighlighter
    {
        /// <summary>Počet druhů (délka pole vrstev).</summary>
        public const int KindCount = (int)CodeKind.Comment + 1;

        private static readonly HashSet<string> ControlWords = new HashSet<string>
        {
            "if", "elif", "else", "for", "while", "break", "continue", "return", "pass", "import", "from", "as",
            "try", "except", "finally", "raise", "with", "yield", "assert", "del",
        };

        private static readonly HashSet<string> KeywordWords = new HashSet<string>
        {
            "def", "class", "lambda", "and", "or", "not", "in", "is", "global", "nonlocal", "True", "False", "None",
        };

        private static readonly HashSet<string> TypeWords = new HashSet<string>
        {
            "int", "float", "str", "bool", "list", "dict", "tuple", "set", "frozenset", "bytes", "object",
        };

        /// <summary>Komentář, text (i neukončený, právě psaný), číslo, slovo. Na pořadí záleží: # uvnitř textu není komentář.</summary>
        private static readonly Regex Tokens = new Regex(
            @"(?<comment>\#[^\n]*)" +
            @"|(?<string>(?:\b[rRbBuUfF]{1,2})?(?:" +
                @"""""""(?:\\[\s\S]|[^\\])*?(?:""""""|\z)|'''(?:\\[\s\S]|[^\\])*?(?:'''|\z)" +
                @"|""(?:\\.|[^""\\\n])*""?|'(?:\\.|[^'\\\n])*'?))" +
            @"|(?<number>\b(?:0[xX][0-9a-fA-F]+|0[bB][01]+|0[oO][0-7]+|\d+(?:\.\d*)?(?:[eE][+-]?\d+)?))" +
            @"|(?<word>[^\W\d]\w*)");

        /// <summary>Rozdělí kód na vrstvy.</summary>
        /// <param name="code">Kód s řádky oddělenými \n.</param>
        /// <returns>Pole podle <see cref="CodeKind"/>; vrstva bez jediného znaku je null.</returns>
        public static string[] Split(string code)
        {
            var layers = new char[KindCount][];
            int done = 0;
            string previousWord = null;
            foreach (Match match in Tokens.Matches(code))
            {
                Put(layers, code, CodeKind.Plain, done, match.Index);
                done = match.Index + match.Length;
                CodeKind kind;
                if (match.Groups["word"].Success)
                {
                    kind = WordKind(code, match.Value, done, previousWord);
                    previousWord = match.Value;
                }
                else
                {
                    kind = match.Groups["comment"].Success ? CodeKind.Comment
                        : match.Groups["string"].Success ? CodeKind.String
                        : CodeKind.Number;
                    previousWord = null;
                }
                Put(layers, code, kind, match.Index, done);
            }
            Put(layers, code, CodeKind.Plain, done, code.Length);

            var result = new string[KindCount];
            for (int i = 0; i < KindCount; i++)
                result[i] = layers[i] == null ? null : new string(layers[i]);
            return result;
        }

        /// <summary>Druh slova podle slovníku, předchozího slova (def, class) a závorky za ním (volání).</summary>
        private static CodeKind WordKind(string code, string word, int end, string previousWord)
        {
            if (ControlWords.Contains(word))
                return CodeKind.Control;
            if (KeywordWords.Contains(word))
                return CodeKind.Keyword;
            if (previousWord == "class" || TypeWords.Contains(word))
                return CodeKind.Type;
            while (end < code.Length && code[end] == ' ')
                end++;
            return previousWord == "def" || (end < code.Length && code[end] == '(') ? CodeKind.Function : CodeKind.Variable;
        }

        /// <summary>Zkopíruje úsek kódu do vrstvy; samé bílé znaky vrstvu nezakládají.</summary>
        private static void Put(char[][] layers, string code, CodeKind kind, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                if (char.IsWhiteSpace(code[i]))
                    continue;
                char[] layer = layers[(int)kind] ?? (layers[(int)kind] = Blank(code));
                layer[i] = code[i];
            }
        }

        /// <summary>Prázdná vrstva: samé mezery, konce řádků a tabulátory zůstávají, ať sedí pozice.</summary>
        private static char[] Blank(string code)
        {
            char[] blank = code.ToCharArray();
            for (int i = 0; i < blank.Length; i++)
                if (blank[i] != '\n' && blank[i] != '\t')
                    blank[i] = ' ';
            return blank;
        }
    }
}
