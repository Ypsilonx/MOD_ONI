using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ModCheck
{
    /// <summary>Jedna verze hry (složka s DLL): dohledávání typů a členů, build a textové konstanty.</summary>
    internal sealed class GameVersion
    {
        private readonly DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
        private readonly ModuleDefinition game;

        /// <param name="managedDir">Složka Managed hry nebo její uložená kopie.</param>
        /// <param name="modDirs">Složky modů; mody mohou odkazovat na DLL jiného modu.</param>
        public GameVersion(string managedDir, IEnumerable<string> modDirs)
        {
            foreach (string dir in resolver.GetSearchDirectories())
                resolver.RemoveSearchDirectory(dir);
            resolver.AddSearchDirectory(managedDir);
            foreach (string dir in modDirs)
                resolver.AddSearchDirectory(dir);
            game = Read(Path.Combine(managedDir, "Assembly-CSharp.dll"));
        }

        /// <summary>Číslo buildu hry (KleiVersion.ChangeList).</summary>
        public string Build =>
            game.GetType("KleiVersion")?.Fields.FirstOrDefault(f => f.Name == "ChangeList")?.Constant?.ToString() ?? "?";

        /// <summary>Načte DLL do paměti (soubor nezůstane zamčený) s dohledáváním v této verzi hry.</summary>
        public ModuleDefinition Read(string path) =>
            ModuleDefinition.ReadModule(new MemoryStream(File.ReadAllBytes(path)),
                new ReaderParameters { AssemblyResolver = resolver });

        /// <summary>Všechny texty v kódu hry, konstanty a názvy členů enumů (ID budov, technologií, kategorií…).</summary>
        public HashSet<string> CollectStrings() => CollectStrings(game, literals: true);

        /// <summary>Texty z jedné DLL.</summary>
        /// <param name="module">Prohledávaná DLL.</param>
        /// <param name="literals">true = i texty v tělech metod, false = jen konstanty a enumy.</param>
        public static HashSet<string> CollectStrings(ModuleDefinition module, bool literals)
        {
            var found = new HashSet<string>();
            foreach (var type in module.GetTypes())
            {
                foreach (var field in type.Fields)
                {
                    if (field.Constant is string text)
                        found.Add(text);
                    else if (type.IsEnum)
                        found.Add(field.Name);
                }
                if (!literals)
                    continue;
                foreach (var method in type.Methods.Where(m => m.HasBody))
                    foreach (var instruction in method.Body.Instructions)
                        if (instruction.OpCode == OpCodes.Ldstr)
                            found.Add((string)instruction.Operand);
            }
            return found;
        }
    }
}
