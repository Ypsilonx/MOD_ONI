using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ModCheck
{
    /// <summary>Výsledek kontroly jedné DLL modu proti jedné verzi hry.</summary>
    internal sealed class ModReport
    {
        /// <summary>Nalezené problémy (text je zároveň klíč pro porovnání s výchozí verzí).</summary>
        public SortedSet<string> Problems { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>Metody hry, které mod patchuje: název → otisk těla.</summary>
        public Dictionary<string, string> PatchTargets { get; } = new Dictionary<string, string>();

        /// <summary>Enumy hry, které mod používá: název → hodnoty (při kompilaci se kopírují do DLL modu).</summary>
        public Dictionary<string, string> Enums { get; } = new Dictionary<string, string>();

        /// <summary>Patche, jejichž cíl se určuje až za běhu; nástroj je neověří.</summary>
        public SortedSet<string> Unverifiable { get; } = new SortedSet<string>(StringComparer.Ordinal);
    }

    /// <summary>Kontroluje odkazy modu na hru: typy, členy, abstraktní metody a cíle Harmony patchů.</summary>
    internal static class ModInspector
    {
        private static readonly string[] PatchKinds = { "Prefix", "Postfix", "Transpiler", "Finalizer" };

        /// <summary>Zkontroluje DLL modu načtenou přes <see cref="GameVersion.Read"/>.</summary>
        public static ModReport Inspect(ModuleDefinition module)
        {
            var report = new ModReport();
            CheckReferences(module, report);
            foreach (var type in module.GetTypes())
            {
                if (type.IsClass && !type.IsAbstract)
                    CheckAbstractMembers(type, report);
                CheckPatches(type, report);
            }
            return report;
        }

        /// <summary>Ověří, že existuje každý typ a člen, na který DLL odkazuje.</summary>
        private static void CheckReferences(ModuleDefinition module, ModReport report)
        {
            foreach (var reference in module.GetTypeReferences())
            {
                var type = TryResolve(reference);
                if (type == null)
                    report.Problems.Add($"chybí typ {reference.FullName} [{reference.Scope.Name}]");
                else if (type.IsEnum && type.Module.Name.StartsWith("Assembly-CSharp", StringComparison.Ordinal))
                    report.Enums[type.FullName] = string.Join(",",
                        type.Fields.Where(f => f.HasConstant).Select(f => $"{f.Name}={f.Constant}"));
            }
            foreach (var member in module.GetMemberReferences())
            {
                // Metody polí (Get/Set/Address) vytváří runtime, v žádné DLL nejsou.
                // Chybějící typ už je nahlášený, jeho členy nevypisovat.
                if (member.DeclaringType is ArrayType || TryResolve(member.DeclaringType) == null)
                    continue;
                bool exists;
                try { exists = member.Resolve() != null; }
                catch (AssemblyResolutionException) { exists = false; }
                if (!exists)
                    report.Problems.Add($"chybí člen {member.FullName}");
            }
        }

        /// <summary>Najde abstraktní metody předků a rozhraní, které typ neimplementuje (hra nějakou přidala).</summary>
        private static void CheckAbstractMembers(TypeDefinition type, ModReport report)
        {
            var chain = Chain(type).ToList();
            for (int i = 1; i < chain.Count; i++)
                foreach (var method in chain[i].Methods.Where(m => m.IsAbstract))
                    if (!chain.Take(i).Any(t => t.Methods.Any(m => !m.IsAbstract && SameShape(m, method))))
                        report.Problems.Add($"{type.Name} neimplementuje {method.FullName}");

            foreach (var item in type.Interfaces)
            {
                var definition = TryResolve(item.InterfaceType);
                if (definition == null)
                    continue;
                foreach (var method in definition.Methods.Where(m => m.IsAbstract))
                    if (!chain.Any(t => t.Methods.Any(m => SameShape(m, method))))
                        report.Problems.Add($"{type.Name} neimplementuje {method.FullName}");
            }
        }

        /// <summary>Ověří cíle [HarmonyPatch] na typu i na jeho metodách.</summary>
        private static void CheckPatches(TypeDefinition type, ModReport report)
        {
            var onType = PatchAttributes(type);
            var annotated = type.Methods.Where(m => PatchAttributes(m).Count > 0).ToList();
            if (onType.Count == 0 && annotated.Count == 0)
                return;
            if (type.Methods.Any(m => m.Name.StartsWith("TargetMethod", StringComparison.Ordinal)))
            {
                report.Unverifiable.Add(type.FullName);
                return;
            }
            if (annotated.Count == 0)
                CheckPatch(type, onType, type.Methods.Where(m => PatchKind(m) != null), report);
            foreach (var method in annotated)
                CheckPatch(type, onType.Concat(PatchAttributes(method)), new[] { method }, report);
        }

        /// <summary>Ověří jeden patch: existenci cíle a názvy parametrů a polí, které si patch bere.</summary>
        private static void CheckPatch(TypeDefinition patch, IEnumerable<CustomAttribute> attributes,
            IEnumerable<MethodDefinition> patchMethods, ModReport report)
        {
            TypeReference targetType = null;
            string name = null;
            int methodType = 0;
            string[] parameters = null;
            foreach (var argument in attributes.SelectMany(a => a.ConstructorArguments))
            {
                if (argument.Value is TypeReference reference)
                    targetType = reference;
                else if (argument.Value is string text)
                    name = text;
                else if (argument.Type.Name == "MethodType")
                    methodType = (int)argument.Value;
                else if (argument.Value is CustomAttributeArgument[] items && argument.Type.FullName == "System.Type[]")
                    parameters = items.Select(i => ((TypeReference)i.Value).FullName).ToArray();
            }
            if (targetType == null)
            {
                report.Unverifiable.Add(patch.FullName);
                return;
            }
            var target = TryResolve(targetType);
            if (target == null)
                return; // chybějící typ už hlásí CheckReferences

            // Hodnoty HarmonyLib.MethodType: 1 getter, 2 setter, 3 konstruktor, 4 statický konstruktor.
            name = methodType switch
            {
                1 => "get_" + name, 2 => "set_" + name, 3 => ".ctor", 4 => ".cctor", _ => name,
            };
            string key = $"{target.Name}.{name}";
            var candidates = target.Methods.Where(m => m.Name == name && (parameters == null
                || m.Parameters.Select(p => p.ParameterType.FullName.TrimEnd('&')).SequenceEqual(parameters))).ToList();
            if (candidates.Count != 1)
            {
                report.Problems.Add(candidates.Count == 0
                    ? $"patch {patch.Name}: cíl {key} neexistuje"
                    : $"patch {patch.Name}: cíl {key} je nejednoznačný ({candidates.Count} přetížení)");
                return;
            }
            var method = candidates[0];
            report.PatchTargets[key] = Fingerprint(method);

            foreach (var parameter in patchMethods.Where(m => PatchKind(m) != "Transpiler").SelectMany(m => m.Parameters))
            {
                // Harmony: ___pole = soukromé pole, __xxx = speciální hodnoty, jinak název parametru cíle.
                if (parameter.Name.StartsWith("___", StringComparison.Ordinal))
                {
                    if (!Chain(target).Any(t => t.Fields.Any(f => f.Name == parameter.Name.Substring(3))))
                        report.Problems.Add($"patch {key}: chybí pole {parameter.Name.Substring(3)}");
                }
                else if (!parameter.Name.StartsWith("__", StringComparison.Ordinal) && !parameter.HasCustomAttributes
                         && method.Parameters.All(p => p.Name != parameter.Name))
                {
                    report.Problems.Add($"patch {key}: cíl nemá parametr {parameter.Name}");
                }
            }
        }

        /// <summary>Otisk metody: signatura a instrukce bez offsetů, aby se lišil jen při změně kódu.</summary>
        private static string Fingerprint(MethodDefinition method) =>
            method.FullName + (method.HasBody
                ? string.Join("\n", method.Body.Instructions.Select(i => i.OpCode.Name + " " + Operand(i.Operand)))
                : "");

        /// <summary>Text operandu; u skoků jen značka, protože offset se mění s délkou kódu.</summary>
        private static string Operand(object operand) =>
            operand is Instruction || operand is Instruction[] ? "skok" : operand?.ToString();

        /// <summary>Druh patche podle atributu nebo názvu metody, null = není to patch metoda.</summary>
        private static string PatchKind(MethodDefinition method) =>
            PatchKinds.FirstOrDefault(k => method.Name == k
                || method.CustomAttributes.Any(a => a.AttributeType.Name == "Harmony" + k));

        /// <summary>Atributy [HarmonyPatch] na typu nebo metodě.</summary>
        private static List<CustomAttribute> PatchAttributes(ICustomAttributeProvider provider) =>
            provider.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch").ToList();

        /// <summary>Stejný název (i u explicitní implementace rozhraní) a počet parametrů.</summary>
        private static bool SameShape(MethodDefinition candidate, MethodDefinition method) =>
            (candidate.Name == method.Name || candidate.Name.EndsWith("." + method.Name, StringComparison.Ordinal))
            && candidate.Parameters.Count == method.Parameters.Count;

        /// <summary>Typ a jeho předci.</summary>
        private static IEnumerable<TypeDefinition> Chain(TypeDefinition type)
        {
            for (; type != null; type = type.BaseType == null ? null : TryResolve(type.BaseType))
                yield return type;
        }

        /// <summary>Dohledá typ; null, když chybí on nebo celá jeho DLL.</summary>
        private static TypeDefinition TryResolve(TypeReference reference)
        {
            try { return reference.Resolve(); }
            catch (AssemblyResolutionException) { return null; }
        }
    }
}
