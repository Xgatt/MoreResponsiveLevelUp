using HarmonyLib;
using Kingmaker.UI.MVVM._PCView.CharGen.Phases.Class;
using Kingmaker.UI.MVVM._PCView.CharGen.Phases.FeatureSelector;
using Kingmaker.UI.MVVM._PCView.CharGen.Phases.Race;
using Kingmaker.UI.MVVM._VM.CharGen.Phases.FeatureSelector;
using Kingmaker.UI.MVVM._VM.Other.NestedSelectionGroup;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UI.MVVM._VM.Tooltip.Utils;
using Owlcat.Runtime.UI.Tooltips;
using UnityModManagerNet;

namespace MoreResponsiveLevelUp
{
    #if DEBUG
    [EnableReloading]
    #endif
    public static class Main
    {
        public static UnityModManager.ModEntry.ModLogger Log;

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Log = modEntry.Logger;
            Log.Log($"Using Harmony {typeof(Harmony).Assembly.GetName().Version}");

            var harmony = new Harmony(modEntry.Info.Id);
            harmony.PatchAll();
            #if DEBUG
                modEntry.OnGUI = entry =>
                {
                    KeepRoadmapRowsData.Enabled = UnityEngine.GUILayout.Toggle(
                        KeepRoadmapRowsData.Enabled,
                        " Progression roadmap: redraw only the rows that changed"
                    );
                    MergeFeatureRebuilds.Enabled = UnityEngine.GUILayout.Toggle(
                        MergeFeatureRebuilds.Enabled,
                        " Changing a pick: rebuild the preview only once"
                    );
                    LevelUpLeakFix.Enabled = UnityEngine.GUILayout.Toggle(
                        LevelUpLeakFix.Enabled,
                        " Leak fix: free the level-up controller when the screen closes (applies next time level-up opens)"
                    );
                    BatchSpellKenningUpdates.Enabled = UnityEngine.GUILayout.Toggle(
                        BatchSpellKenningUpdates.Enabled,
                        " Spell Kenning (TTT): rebuild once per preview instead of once per spell"
                    );
                    KeepRoadmapActive.Enabled = UnityEngine.GUILayout.Toggle(
                        KeepRoadmapActive.Enabled,
                        " Roadmap: hide it instead of switching it off when you change pages"
                    );
                };

                modEntry.OnUnload = entry =>
                {
                    harmony.UnpatchAll(entry.Info.Id);
                    return true;
                };
            #endif

            Log.Log("Patches applied - class, feat and race details now update on click, not hover");
            return true;
        }
    }

    /*********************************************************************/
    /************************* CLASS SELECTION ***************************/
    /*********************************************************************/

    [HarmonyPatch(typeof(CharGenClassSelectorItemPCView), nameof(CharGenClassSelectorItemPCView.OnPointerEnter))]
    static class NoDetailsOnClassHover
    {
        static bool Prefix() => false;
    }
    
    // Class panel no longer needs to reset when leaving hover preview
    [HarmonyPatch(typeof(CharGenClassPhaseDetailedPCView), nameof(CharGenClassPhaseDetailedPCView.OnPointerExit))]
    static class NoClassPanelRefreshOnExit
    {
        static bool Prefix() => false;
    }

    /*********************************************************************/
    /************************** RACE SELECTION ***************************/
    /*********************************************************************/

    // Hover over a race: do nothing
    [HarmonyPatch(typeof(CharGenRaceSelectorItemPCView), nameof(CharGenRaceSelectorItemPCView.OnPointerEnter))]
    static class NoDetailsOnRaceHover
    {
        static bool Prefix() => false;
    }

    // Leaving the race: don't rebuild details
    [HarmonyPatch(typeof(CharGenRacePhaseDetailedPCView), nameof(CharGenRacePhaseDetailedPCView.OnPointerExit))]
    static class NoRacePanelResetOnExit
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
    [HarmonyPatch(typeof(CharGenFeatureSelectorPhaseDetailedPCView), nameof(CharGenFeatureSelectorPhaseDetailedPCView.OnPointerExit))]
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