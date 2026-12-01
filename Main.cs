using HarmonyLib;
using Kingmaker.UI.MVVM._PCView.CharGen.Phases.Class;
using Kingmaker.UI.MVVM._PCView.CharGen.Phases.FeatureSelector;
using Kingmaker.UI.MVVM._VM.CharGen.Phases.FeatureSelector;
using Kingmaker.UI.MVVM._VM.Other.NestedSelectionGroup;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UI.MVVM._VM.Tooltip.Utils;
using Owlcat.Runtime.UI.Tooltips;
using System;
using UnityEngine;
using UnityModManagerNet;

namespace MoreResponsiveLevelUp
{
    public static class Main
    {
        public static UnityModManager.ModEntry.ModLogger Log;

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Log = modEntry.Logger;

            var harmony = new Harmony(modEntry.Info.Id);
            harmony.PatchAll();
            HitchLogger.Install();

            Log.Log("Patches applied - class and feat details now update on click, not hover");
            return true;
        }
    }
    public class HitchLogger : MonoBehaviour
    {
        float m_LastTime;
        int m_LastGcCount;

        public static void Install()
        {
            var go = new GameObject("NoDetailsUpdateOnHover.HitchLogger");
            UnityEngine.Object.DontDestroyOnLoad(go);   // survive scene/area changes
            go.AddComponent<HitchLogger>();
        }

        void Start()
        {
            m_LastTime = Time.realtimeSinceStartup;
            m_LastGcCount = GC.CollectionCount(0);
        }

        void Update()   // Unity calls this once per frame
        {
            float now = Time.realtimeSinceStartup;
            float frameMs = (now - m_LastTime) * 1000f;
            m_LastTime = now;

            int gcCount = GC.CollectionCount(0);
            int gcsThisFrame = gcCount - m_LastGcCount;
            m_LastGcCount = gcCount;

            if (frameMs > 250f)
            {
                long heapMb = GC.GetTotalMemory(false) / (1024 * 1024);
                Main.Log.Log($"HITCH {frameMs:F0} ms | GCs during it: {gcsThisFrame} | heap {heapMb} MB");
            }
        }
    }

    /*********************************************************************/
    /************************* CLASS SELECTION ***************************/
    /*********************************************************************/

    // Target: CharGenClassSelectorItemPCView.OnPointerEnter
    [HarmonyPatch(typeof(CharGenClassSelectorItemPCView), "OnPointerEnter")]
    static class NoDetailsOnClassHover
    {
        static bool Prefix() => false;
    }
    
    // Class panel no longer needs to reset when leaving hover preview
    [HarmonyPatch(typeof(CharGenClassPhaseDetailedPCView), "OnPointerExit")]
    static class NoClassPanelRefreshOnExit
    {
        static bool Prefix() => false;
    }

    /*********************************************************************/
    /************************** FEAT SELECTION ***************************/
    /*********************************************************************/

    // Hover over a feat: do nothing
    [HarmonyPatch(typeof(CharGenFeatureSelectorItemPCView),
                  nameof(CharGenFeatureSelectorItemPCView.OnPointerEnter))]
    static class NoDetailsOnFeatHover
    {
        static bool Prefix() => false;
    }

    // Right-click a feat: show the info window for this feat, not whatever's
    // been selected on the details window
    [HarmonyPatch(typeof(CharGenFeatureSelectorItemVM),
                  nameof(CharGenFeatureSelectorItemVM.TryShowTooltipInfoWindow))]
    static class FeatRightClickShowsThisFeat
    {
        static bool Prefix(CharGenFeatureSelectorItemVM __instance)
        {
            var template = __instance.TooltipTemplate();
            if (template != null)
                TooltipHelper.ShowInfo(template);
            return false;
        }
    }

    // When no feat is chosen yet, don't render a giant list in the details panel and waste time
    [HarmonyPatch(typeof(CharGenFeatureSelectorPhaseVM), nameof(CharGenFeatureSelectorPhaseVM.TooltipTemplate))]
    static class NoPossibleSelectionsList
    {
        static bool Prefix(CharGenFeatureSelectorPhaseVM __instance, ref TooltipBaseTemplate __result)
        {
            var state = __instance.FeatureSelectorStateVM;
            // feat chosen, rebuild it
            if (state.LastSelectedFeature != null) return true;

            var picked = DeepestSelectedItem(state);
            __result = picked != null
                ? picked.TooltipTemplate()                                                    // still show lists for nested feat e.g. Weapon Focus
                : new TooltipTemplateSimple(state.Feature.Name, state.Feature.Description);   // nothing picked at all
            return false;
        }

        // Follow selected item -> its sub-list -> that sub-list's selected item etc and return the
        // last item that WAS selected. Helps to not lose the detail panel for sublists.
        internal static CharGenFeatureSelectorItemVM DeepestSelectedItem(CharGenFeatureSelectorStateVM state)
        {
            CharGenFeatureSelectorItemVM found = null;
            while (state != null && state.SelectedItemVM.Value != null)
            {
                found = state.SelectedItemVM.Value;
                state = state.NestedList;
            }
            return found;
        }
    }

    // Same as the class panel: leaving the feat list no longer rebuilds the details panel.
    [HarmonyPatch(typeof(CharGenFeatureSelectorPhaseDetailedPCView), "OnPointerExit")]
    static class NoFeatPanelResetOnExit
    {
        static bool Prefix() => false;
    }

    // Clicking a feat shows its details correctly for nested feat lists (like Weapon Focus)
    [HarmonyPatch(typeof(NestedSelectionGroupEntityVM), nameof(NestedSelectionGroupEntityVM.SetSelectedFromView))]
    static class ClickFeatShowsDetails
    {
        static void Postfix(NestedSelectionGroupEntityVM __instance)
        {
            if (__instance is CharGenFeatureSelectorItemVM feat)
                feat.TryShowTooltip();
        }
    }
}   