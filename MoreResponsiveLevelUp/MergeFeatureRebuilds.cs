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
    }

    [HarmonyPatch(typeof(CharGenFeatureSelectorStateVM), nameof(CharGenFeatureSelectorStateVM.SetFeature))]
    static class MergeFeatureRebuilds_SetFeature
    {
        static void Prefix(CharGenFeatureSelectorStateVM __instance, out bool __state)
        {
            __state = false;
            var controller = __instance.m_LevelUpController;
            if (!MergeFeatureRebuilds.Enabled
                || MergeFeatureRebuilds.Batch != null
                || controller == null
                || controller.AutoCommit) return;

            MergeFeatureRebuilds.Batch = controller;
            __state = true;
        }

        static Exception Finalizer(Exception __exception, bool __state)
        {
            if (!__state) return __exception;

            var controller = MergeFeatureRebuilds.Batch;
            MergeFeatureRebuilds.Batch = null;
            MergeFeatureRebuilds.InUnselect = false;

            try { controller.UpdatePreview(); }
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

    [HarmonyPatch(typeof(LevelUpController), nameof(LevelUpController.UpdatePreview))]
    static class MergeFeatureRebuilds_UpdatePreview
    {
        static bool Prefix(LevelUpController __instance)
        {
            if (!MergeFeatureRebuilds.InUnselect || __instance != MergeFeatureRebuilds.Batch) return true;
            return false;
        }
    }
}