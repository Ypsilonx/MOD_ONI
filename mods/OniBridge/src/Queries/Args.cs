using System;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Čtení parametrů dotazu se srozumitelnou chybou.</summary>
    internal static class Args
    {
        /// <summary>Povinný celočíselný parametr.</summary>
        public static int Int(JObject args, string name) =>
            args[name]?.Type == JTokenType.Integer
                ? (int)args[name]
                : throw new BridgeException($"Parametr '{name}' musí být celé číslo.");

        /// <summary>Povinný textový parametr.</summary>
        public static string Text(JObject args, string name) =>
            args[name]?.Type == JTokenType.String
                ? (string)args[name]
                : throw new BridgeException($"Parametr '{name}' musí být text.");

        /// <summary>Nepovinný celočíselný parametr, null = není zadaný.</summary>
        public static int? OptionalInt(JObject args, string name) => IsMissing(args, name) ? (int?)null : Int(args, name);

        /// <summary>Nepovinný textový parametr, null = není zadaný.</summary>
        public static string OptionalText(JObject args, string name) => IsMissing(args, name) ? null : Text(args, name);

        private static bool IsMissing(JObject args, string name) =>
            args[name] == null || args[name].Type == JTokenType.Null;
    }
}
