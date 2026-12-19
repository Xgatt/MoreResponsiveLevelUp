using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.UI.Common;
using Kingmaker.UI.MVVM._PCView.ServiceWindows.CharacterInfo.Sections.Progression.Feats;
using Kingmaker.UI.MVVM._PCView.ServiceWindows.CharacterInfo.Sections.Progression.Level;
using Kingmaker.UI.MVVM._PCView.ServiceWindows.CharacterInfo.Sections.Progression.Main;
using Kingmaker.UI.MVVM._VM.ServiceWindows.CharacterInfo.Sections.Progression.Feats;
using Kingmaker.UI.MVVM._VM.ServiceWindows.CharacterInfo.Sections.Progression.Main;
using Kingmaker.UnitLogic;
using Owlcat.Runtime.UI.MVVM;
using UniRx;

namespace MoreResponsiveLevelUp
{
    // Vanilla: every level-up pick throws away the roadmap and rebuilds everything
    // This mod: after the viewmodel is rebuilt, compare each row with the old one. If identical, rows keep
    //   their old viewmodel, and views are left alone

    // Data side
    [HarmonyPatch(typeof(UnitProgressionVM), "RefreshData")]
    static class KeepRoadmapRowsData
    {
        public static bool Enabled = true;

        static UnitProgressionVM s_Refreshing;
        static readonly List<ClassProgressionVM> s_OldClassRows = new List<ClassProgressionVM>();
        static readonly List<ProgressionVM> s_OldSharedRows = new List<ProgressionVM>();
        static FeatProgressionVM s_OldFeatsRow;

        static void Prefix(UnitProgressionVM __instance)
        {
            DisposeLeftovers();
            if (!Enabled) return;

            s_OldClassRows.AddRange(__instance.ClassProgressionVms);
            __instance.ClassProgressionVms.Clear();
            s_OldSharedRows.AddRange(__instance.SharedProgressionVms);
            __instance.SharedProgressionVms.Clear();
            s_OldFeatsRow = __instance.FeatProgressionVM;
            __instance.FeatProgressionVM = null;
            s_Refreshing = __instance;
        }

        static void Postfix(UnitProgressionVM __instance)
        {
            if (__instance != s_Refreshing) return;
            s_Refreshing = null;
            KeepUnchangedRows(__instance.ClassProgressionVms, s_OldClassRows);
            KeepUnchangedRows(__instance.SharedProgressionVms, s_OldSharedRows);
            KeepUnchangedFeatsRow(__instance);
        }

        static int KeepUnchangedRows<T>(List<T> fresh, List<T> old) where T : BaseDisposable
        {
            int kept = 0;
            for (int i = 0; i < fresh.Count && i < old.Count; i++)
            {
                if (!SameContent(fresh[i], old[i])) continue;
                SafeDispose(fresh[i]);
                fresh[i] = old[i];
                old[i] = null;
                kept++;
            }
            foreach (var row in old) SafeDispose(row);
            old.Clear();
            return kept;
        }

        static bool KeepUnchangedFeatsRow(UnitProgressionVM vm)
        {
            var fresh = vm.FeatProgressionVM;
            var old = s_OldFeatsRow;
            s_OldFeatsRow = null;
            if (fresh != null && old != null && SameContent(fresh, old))
            {
                SafeDispose(fresh);
                vm.FeatProgressionVM = old;
                return true;
            }
            SafeDispose(old);
            return false;
        }

        // fallback to vanilla if the comparison fails for whatever reason
        static bool SameContent(object fresh, object old)
        {
            try
            {
                return VmFingerprint.Of(fresh) == VmFingerprint.Of(old);
            }
            catch (Exception e)
            {
                Main.Log.Error($"Roadmap: comparing rows failed, redrawing it instead: {e}");
                return false;
            }
        }

        static void DisposeLeftovers()
        {
            foreach (var row in s_OldClassRows) SafeDispose(row);
            s_OldClassRows.Clear();
            foreach (var row in s_OldSharedRows) SafeDispose(row);
            s_OldSharedRows.Clear();
            SafeDispose(s_OldFeatsRow);
            s_OldFeatsRow = null;
            s_Refreshing = null;
        }

        // Another mod's Dispose patch was messing this up, so adding a safety wrapper around dispose
        static void SafeDispose(BaseDisposable row)
        {
            if (row == null) return;
            try
            {
                row.Dispose();
            }
            catch (Exception e)
            {
                Main.Log.Log($"Roadmap: another mod's Dispose failed on {row.GetType().Name}, ignoring it: {e.Message}");
            }
        }
    }

    // view side: rebind only the row views whose view model changed
    [HarmonyPatch(typeof(UnitProgressionView), "RefreshView")]
    static class KeepRoadmapRowsView
    {
        static bool Prefix(UnitProgressionView __instance, bool ___m_Shown,
                           LevelProgressionView ___m_LevelProgressionView,
                           FeatProgressionView ___m_FeatProgressionView,
                           WidgetListMVVM ___m_WidgetListClasses,
                           WidgetListMVVM ___m_WidgetListSharedProgressions)
        {
            if (!KeepRoadmapRowsData.Enabled || !___m_Shown) return true;
            var vm = __instance.GetViewModel() as UnitProgressionVM;
            if (vm == null) return true;

            // row added or removed - since stuff may not line up, let base game behavior handle the layout
            if (___m_WidgetListClasses.VisibleEntries.Count != vm.ClassProgressionVms.Count) return true;
            if (___m_WidgetListSharedProgressions.VisibleEntries.Count != vm.SharedProgressionVms.Count) return true;

            ___m_LevelProgressionView.Bind(vm.LevelProgressionVM);
            if (___m_FeatProgressionView != null && !ReferenceEquals(___m_FeatProgressionView.GetViewModel(), vm.FeatProgressionVM))
                ___m_FeatProgressionView.Bind(vm.FeatProgressionVM);
            
            RebindChanged(___m_WidgetListClasses, vm.ClassProgressionVms);
            RebindChanged(___m_WidgetListSharedProgressions, vm.SharedProgressionVms);
            return false;
        }

        static void RebindChanged(WidgetListMVVM list, IList rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var widget = list.VisibleEntries[i];
                var shown = (widget as IHasViewModel)?.GetViewModel();
                if (!ReferenceEquals(shown, rows[i]))
                    widget.BindWidgetVM((IViewModel)rows[i]);
            }
        }
    }

    // Helps to compare ViewModel instances by serializing each
    static class VmFingerprint
    {
        static readonly Dictionary<Type, List<FieldInfo>> s_Fields = new Dictionary<Type, List<FieldInfo>>();
        static readonly Dictionary<Type, PropertyInfo> s_ReactiveValue = new Dictionary<Type, PropertyInfo>();
        static readonly Dictionary<Type, Kind> s_Kinds = new Dictionary<Type, Kind>();

        public static string Of(object viewModel)
        {
            var sb = new StringBuilder(4096);
            Walk(viewModel, sb, new HashSet<object>(ByReference.Instance), 0);
            return sb.ToString();
        }

        static void Walk(object value, StringBuilder sb, HashSet<object> seen, int depth)
        {
            if (value == null) { sb.Append("null;"); return; }
            var type = value.GetType();

            var kind = KindOf(type);
            switch (kind)
            {
                case Kind.Primitive:
                    sb.Append(value).Append(';');
                    return;
                case Kind.Blueprint:
                    sb.Append(((SimpleBlueprint)value).AssetGuid).Append(';');
                    return;
                case Kind.UnityObject:
                    var unityObject = (UnityEngine.Object)value;
                    sb.Append(unityObject != null ? unityObject.name : "destroyed").Append(';');
                    return;
                case Kind.Skip:
                    return;
            }

            if (depth > 24) { sb.Append("deep;"); return; }
            if (!type.IsValueType && !seen.Add(value)) { sb.Append("seen;"); return; }
            switch (kind)
            {
                case Kind.Reactive:
                    Walk(s_ReactiveValue[type].GetValue(value), sb, seen, depth + 1);
                    return;
                case Kind.List:
                    sb.Append('[');
                    foreach (var item in (IEnumerable)value) Walk(item, sb, seen, depth + 1);
                    sb.Append(']');
                    return;
                default:
                    sb.Append('{');
                    foreach (var field in Fields(type)) Walk(field.GetValue(value), sb, seen, depth + 1);
                    sb.Append('}');
                    return;
            }
        }

        enum Kind { Primitive, Blueprint, UnityObject, Skip, Reactive, List, Fields }

        static Kind KindOf(Type type)
        {
            if (s_Kinds.TryGetValue(type, out var kind)) return kind;

            if (type.IsPrimitive || type.IsEnum || type == typeof(string)) kind = Kind.Primitive;
            else if (typeof(SimpleBlueprint).IsAssignableFrom(type)) kind = Kind.Blueprint;
            else if (typeof(UnityEngine.Object).IsAssignableFrom(type)) kind = Kind.UnityObject;
            else if (typeof(Delegate).IsAssignableFrom(type) || IsUnitState(type)) kind = Kind.Skip;
            else if (ReactiveValue(type) != null) kind = Kind.Reactive;
            else if (IsObservable(type)) kind = Kind.Skip;
            else if (typeof(IEnumerable).IsAssignableFrom(type)) kind = Kind.List;
            else kind = Kind.Fields;

            s_Kinds[type] = kind;
            return kind;
        }

        static bool IsUnitState(Type type)
        {
            if (type == typeof(UnitDescriptor) || type == typeof(UnitProgressionData) || type == typeof(Spellbook))
                return true;
            for (var t = type; t != null; t = t.BaseType)
                if (t.Namespace != null && t.Namespace.StartsWith("Kingmaker.EntitySystem")) return true;
            return false;
        }

        static List<FieldInfo> Fields(Type type)
        {
            if (s_Fields.TryGetValue(type, out var fields)) return fields;
            fields = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(object) && t != typeof(BaseDisposable); t = t.BaseType)
                fields.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            s_Fields[type] = fields;
            return fields;
        }

        static PropertyInfo ReactiveValue(Type type)
        {
            if (s_ReactiveValue.TryGetValue(type, out var property)) return property;
            property = null;
            foreach (var i in type.GetInterfaces())
                if (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyReactiveProperty<>))
                    property = i.GetProperty("Value");
            s_ReactiveValue[type] = property;
            return property;
        }

        static bool IsObservable(Type type)
        {
            foreach (var i in type.GetInterfaces())
                if (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IObservable<>)) return true;
            return false;
        }

        sealed class ByReference : IEqualityComparer<object>
        {
            public static readonly ByReference Instance = new ByReference();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}