using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.UnitLogic.Class.LevelUp;
using Owlcat.Runtime.UniRx;
using UniRx;

namespace MoreResponsiveLevelUp
{
    // Vanilla LevelUpController.UpdateCommand subscription registers with a global object that's never destroyed.
    // Handle's thrown away, so nothing disposes it later. That object ends up keeping the controller alive for the 
    // rest of the gaming session (and it multiplies, since it's one per level up / chargen screen).
    //
    // The "Performance Improve" mod found and came up with a fix fox this, so credit to them. But I think writing a 
    // transpiler that has to run on an exact game version like they did is a bit of an unnecessary complication.
    // 
    // Arguably, the idea from Performance Improve is "cleaner" since it only targets the one `pop` that leaves the 
    // undisposed object. So this one can be considered an alternate approach with the same result and a slightly less clean
    // idea -- which is to take over the first-use subscription, rewrite exactly what it was doing anyway, but just keep the
    // reference in memory to throw it away later.
    //
    // My preference is this mod's approach for a couple of reasons:
    //   1. The Performance Improve mod does a bunch of unnecessary things beyond just catching the `pop`
    //      a. it adds thread locking on something that runs only on the main thread
    //      b. adds two layers of checks to make sure their transpiler only runs on the version
    //         of the code it was written for (IL shape check + hash check, with the latter being unnecessary)
    //   2. I think prefix / postfix code is just easier to read and maintain than transpiler code
    //   3. Owlcat is likely to never update the game again, so this specific IL that we're rebuilding into C#
    //      is unlikely to ever change. In case it does, it's easier to update this postfix than to rewrite a transpiler
    // 
    // Fix: do the first-use work here, keep the handle, dispose it when controller stops
    static class LevelUpLeakFix
    {
        public static bool Enabled = true;

        static readonly Dictionary<LevelUpController, IDisposable> s_Subscriptions = new Dictionary<LevelUpController, IDisposable>();
        static readonly Action<LevelUpController> TryUpdateDoll =
            AccessTools.MethodDelegate<Action<LevelUpController>>(
                AccessTools.Method(typeof(LevelUpController), "TryUpdateDoll")
            );

        static readonly Func<LevelUpController, ReactiveCommand> GetLateUpdateCommand =
            AccessTools.MethodDelegate<Func<LevelUpController, ReactiveCommand>>(
                AccessTools.PropertyGetter(typeof(LevelUpController), "UpdateCommandOnLateUpdate")
            );
        
        [HarmonyPatch(typeof(LevelUpController), nameof(LevelUpController.UpdateCommand), MethodType.Getter)]
        static class CreateCommand
        {
            // runs before vanilla getter. even if we fill m_UpdateCommand first, vanilla getter will see it's set
            // and just return it without Subscribing on its own
            static void Prefix(LevelUpController __instance, ref ReactiveCommand ___m_UpdateCommand)
            {
                if (___m_UpdateCommand != null) return; // skip if not first use
                if (!Enabled) return;

                if (__instance.Stopped)
                {
                    ___m_UpdateCommand = new ReactiveCommand();
                    return;
                }

                var controller = __instance;
                var command = new ReactiveCommand();
                ___m_UpdateCommand = command;

                // the only way I wrote this next line was by asking Claude to dump the vanilla getter's IL and converting it to c#
                // equivalent code. This part does exactly what the game's subscription does, but it preserves the object 
                // so it can be disposed after Stop
                s_Subscriptions[controller] = GetLateUpdateCommand(controller)
                    .ObserveLastValueOnLateUpdate()
                    .Subscribe(_ =>
                    {
                        TryUpdateDoll(controller);
                        command.Execute();
                    });
            }
        }

        [HarmonyPatch(typeof(LevelUpController), nameof(LevelUpController.Stop))]
        static class DisposeOnStop
        {
            static void Postfix(LevelUpController __instance)
            {
                if (!s_Subscriptions.TryGetValue(__instance, out var subscription)) return;
                s_Subscriptions.Remove(__instance);
                subscription.Dispose();
            }
        }
    }
}