using System;
using HarmonyLib;
using Kingmaker.UI.MVVM._VM.CharGen.Phases.FeatureSelector;
using Kingmaker.UnitLogic.Class.LevelUp;

namespace MoreResponsiveLevelUp
{
    // Vanilla - changing any pick that's already chosen (e.g. you're clicking through feats)
    //   causes the character preview to be rebuilt twice: 
    //   remove old pick -> rebuild -> add new pick -> rebuild
    // This changes it to skip the first rebuild and hold it till the new pick is in.
    // It'll still enforce compatibility, requirements, etc. 
    static class MergeFeatureRebuilds
    {
        public static bool Enabled = true;

        // the controller whose unselect rebuild we may skip
        internal static LevelUpController Batch;
        internal static bool InUnselect;

        internal static readonly Action<LevelUpController> UpdatePreview =
            AccessTools.MethodDelegate<Action<LevelUpController>>(
                AccessTools.Method(typeof(LevelUpController), "UpdatePreview")
            );
    }

    [HarmonyPatch(typeof(CharGenFeatureSelectorStateVM), "SetFeature")]
    static class MergeFeatureRebuilds_SetFeature
    {
        static void Prefix(LevelUpController ___m_LevelUpController, out bool __state)
        {
            __state = false;
            if (!MergeFeatureRebuilds.Enabled
                || MergeFeatureRebuilds.Batch != null
                || ___m_LevelUpController == null
                || ___m_LevelUpController.AutoCommit) return;

            MergeFeatureRebuilds.Batch = ___m_LevelUpController;
            __state = true;
        }

        static Exception Finalizer(Exception __exception, bool __state)
        {
            if (!__state) return __exception;

            var controller = MergeFeatureRebuilds.Batch;
            MergeFeatureRebuilds.Batch = null;
            MergeFeatureRebuilds.InUnselect = false;

            try { MergeFeatureRebuilds.UpdatePreview(controller); }
            catch (Exception e) { Main.Log.Log($"MergeFeatureRebuilds: catch-up rebuild failed: {e.Message}"); }

            return __exception;
        }
    }

    [HarmonyPatch(typeof(LevelUpController), nameof(LevelUpController.UnselectFeature))]
    static class MergeFeatureRebuilds_Unselect
    {
        static void Prefix(LevelUpController __instance)
        {
            if (__instance == MergeFeatureRebuilds.Batch) MergeFeatureRebuilds.InUnselect = true;
        }

        static void Finalizer()
        {
            MergeFeatureRebuilds.InUnselect = false;
        }
    }

    [HarmonyPatch(typeof(LevelUpController), "UpdatePreview")]
    static class MergeFeatureRebuilds_UpdatePreview
    {
        static bool Prefix(LevelUpController __instance)
        {
            if (!MergeFeatureRebuilds.InUnselect || __instance != MergeFeatureRebuilds.Batch) return true;
            return false;
        }
    }
}