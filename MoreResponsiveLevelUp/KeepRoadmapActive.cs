using HarmonyLib;
using Kingmaker.UI.Common.Animations;
using Kingmaker.UI.MVVM._PCView.CharGen;

namespace MoreResponsiveLevelUp
{
    // Vanilla fully turn OFF the roadmap when entering a page that won't show it (e.g. stats, skills),
    // which causes 2000+ graphics to be turned off. Coming back to a page with the roadmap (e.g. feats)
    // turns those back on, which causes a huge hitch. Cost is ~370ms on the way out and ~900ms on the way in
    // 
    // The game has an "always active" mode for FadeAnimator that lets it fade to invisible and stop
    // receiving clicks without switching the object off. Turning that on for the roadmap here.
    [HarmonyPatch(typeof(CharGenProgressionView), nameof(CharGenProgressionView.BindViewImplementation))]
    static class KeepRoadmapActive
    {
        public static bool Enabled = true;

        static void Prefix(CharGenProgressionView __instance)
        {
            FadeAnimator animator = __instance.m_Animator;
            if (animator == null) return;
            animator.SetAlwaysActive(Enabled);

            // In the always active mode, AppearAnimation won't switch roadmap on, so in case it's off
            // on first open or some other case, turn it on once ourselves.
            if (Enabled && !animator.gameObject.activeSelf)
                animator.gameObject.SetActive(true);
        }
    }
}