using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ModCheck
{
    /// <summary>
    /// Kontroluje ID zadaná textem, která kompilátor nevidí: technologie, kategorie menu, animace
    /// a budovy v návodech BuildAdvisoru. ID v kódu musí být ve hře (nebo konstanta vlastního modu), budova v návodu
    /// může být i z cizího modu. Texty cizích modů se pro kód neberou: zamaskovaly by ID, které hra přejmenovala.
    /// </summary>
    internal static class IdChecker
    {
        private static readonly string[] IdMethods = { "TryGet", "AddBuildingToPlanScreen", "GetBuildingDef" };

        /// <summary>Vrátí problémy s textovými ID v DLL a v návodech (recipes\*.yaml) vedle ní.</summary>
        /// <param name="module">DLL modu.</param>
        /// <param name="modDir">Složka modu.</param>
        /// <param name="known">Texty ze hry a konstanty vlastních modů.</param>
        /// <param name="foreign">Texty z cizích modů.</param>
        public static IEnumerable<string> Check(ModuleDefinition module, string modDir,
            HashSet<string> known, HashSet<string> foreign)
        {
            foreach (string id in IdsInCode(module).Distinct())
                if (!known.Contains(id) && !IsOwnAnim(id, modDir))
                    yield return $"ID \"{id}\" ve hře není";

            string recipes = Path.Combine(modDir, "recipes");
            if (module.Name != Path.GetFileName(modDir) + ".dll" || !Directory.Exists(recipes))
                yield break;
            foreach (string file in Directory.GetFiles(recipes, "*.yaml"))
                foreach (string id in Regex.Matches(File.ReadAllText(file), @"buildingId:\s*(\w+)")
                             .Select(m => m.Groups[1].Value).Distinct())
                    if (!known.Contains(id) && !foreign.Contains(id))
                        yield return $"návod {Path.GetFileName(file)}: budova {id} není ve hře ani v modech";
        }

        /// <summary>Texty předané metodám, které berou ID, a názvy animací (*_kanim).</summary>
        private static IEnumerable<string> IdsInCode(ModuleDefinition module)
        {
            foreach (var method in module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody))
                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.Operand is string text && text.EndsWith("_kanim", StringComparison.Ordinal))
                        yield return text;
                    if (!(instruction.Operand is MethodReference called) || !IdMethods.Contains(called.Name))
                        continue;
                    // Argumenty se načítají těsně před voláním; dál než k předchozímu volání void nehledat.
                    var previous = instruction.Previous;
                    for (int i = 0; i < called.Parameters.Count + 2 && previous != null; i++, previous = previous.Previous)
                        if (previous.OpCode == OpCodes.Ldstr)
                            yield return (string)previous.Operand;
                }
        }

        /// <summary>Animace přibalená v modu: anim\assets\pycpu → pycpu_kanim.</summary>
        private static bool IsOwnAnim(string id, string modDir)
        {
            string anim = Path.Combine(modDir, "anim");
            return id.EndsWith("_kanim", StringComparison.Ordinal) && Directory.Exists(anim)
                && Directory.GetDirectories(anim, id.Substring(0, id.Length - "_kanim".Length), SearchOption.AllDirectories).Length > 0;
        }
    }
}
