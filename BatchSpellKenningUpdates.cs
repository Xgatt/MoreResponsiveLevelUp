using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker.UnitLogic.Class.LevelUp;

namespace MoreResponsiveLevelUp
{
    // TTT Spell Kenning rebuilds its whole conversion table every time you click any
    // char feature in level up screen. This is because on every change, the game rebuilds
    // the whole preview unit for the char, and part of that is adding known spells per level.
    // Spell kenning seems to rebiulds its list every time that changes, which feels wasteful.
    //
    // Here we note which parts need rebuilding and do it once at the end of the replay,
    // instead of once per spell (~80 times per click).
    static class BatchSpellKenningUpdates
    {
        public static bool Enabled = true;

        internal const string PartType = "TabletopTweaks.Core.NewUnitParts.UnitPartSpellKenning";
        internal static readonly MethodInfo UpdateConversions = AccessTools.Method(PartType + ":UpdateConversions");

        internal static int Depth;
        internal static readonly HashSet<object> Pending = new HashSet<object>();
    }

    // Target: TTT's UnitPartSpellKenning.HandleLearnSpell, found by name in TargetMethod()
    // (no typeof, so we don't need a reference to TTT).
    [HarmonyPatch]
    static class BatchSpellKenningUpdates_HandleLearnSpell
    {
        static bool Prepare() => BatchSpellKenningUpdates.UpdateConversions != null;
        static MethodBase TargetMethod() => AccessTools.Method(BatchSpellKenningUpdates.PartType + ":HandleLearnSpell");

        static bool Prefix(object __instance)
        {
            if (BatchSpellKenningUpdates.Depth == 0) return true;
            BatchSpellKenningUpdates.Pending.Add(__instance);
            return false;
        }

    }

    [HarmonyPatch(typeof(LevelUpController), "ApplyLevelUpActions")]
    static class BatchSpellKenningUpdates_ApplyLevelUpActions
    {
        static bool Prepare() => BatchSpellKenningUpdates.UpdateConversions != null;

        static void Prefix(out bool __state)
        {
            __state = BatchSpellKenningUpdates.Enabled;
            if (__state) BatchSpellKenningUpdates.Depth++;
        }

        static void Finalizer(bool __state)
        {
            if (!__state || --BatchSpellKenningUpdates.Depth > 0) return;

            foreach (var part in BatchSpellKenningUpdates.Pending)
            {
                try { BatchSpellKenningUpdates.UpdateConversions.Invoke(part, null); }
                catch (Exception e) { Main.Log.Log($"BatchSpellKenningUpdates: rebuild failed: {e.InnerException?.Message ?? e.Message}"); }
            }
            BatchSpellKenningUpdates.Pending.Clear();
        }
    }
}