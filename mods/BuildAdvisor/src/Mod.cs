using System.IO;
using BuildAdvisor.Colony;
using HarmonyLib;
using KMod;

namespace BuildAdvisor
{
    /// <summary>
    /// Vstupní bod modu. Hra ho najde v DLL a zavolá OnLoad; base.OnLoad aplikuje všechny
    /// [HarmonyPatch] třídy z této assembly.
    /// </summary>
    public class BuildAdvisorMod : UserMod2
    {
        /// <summary>Prefix řádků modu v Player.log, ať jdou snadno vyfiltrovat.</summary>
        public const string LogPrefix = "[BuildAdvisor]";

        /// <summary>Načte mod, zaregistruje Harmony patche a načte návody ze složky recipes\ modu.</summary>
        /// <param name="harmony">Instance Harmony, kterou hra pro mod vytvořila.</param>
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            RecipeStore.Load(Path.Combine(path, "recipes"));
            Debug.Log($"{LogPrefix} Mod loaded!");
        }
    }
}
