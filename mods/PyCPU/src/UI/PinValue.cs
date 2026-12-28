using System;
using System.Globalization;

namespace PyCPU
{
    /// <summary>Čtení ručně zadané hodnoty vstupu v editoru. Čistá logika bez hry, kvůli testům.</summary>
    public static class PinValue
    {
        /// <summary>
        /// Přečte 32bitové číslo desítkově (i záporné), hexadecimálně (0xFF) nebo binárně (0b101).
        /// </summary>
        /// <param name="text">Text z políčka.</param>
        /// <param name="value">Hodnota, null u prázdného políčka (platí skutečný vstup).</param>
        /// <returns>False, když text není číslo.</returns>
        public static bool TryParse(string text, out int? value)
        {
            value = null;
            text = text.Trim();
            if (text.Length == 0)
                return true;
            try
            {
                if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    value = Convert.ToInt32(text.Substring(2), 16);
                else if (text.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
                    value = Convert.ToInt32(text.Substring(2), 2);
                else if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)
                         && number >= int.MinValue && number <= uint.MaxValue)
                    value = unchecked((int)number);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is ArgumentException)
            {
                // Rozepsané nebo neplatné číslo, např. „0x“.
            }
            return value != null;
        }
    }
}
