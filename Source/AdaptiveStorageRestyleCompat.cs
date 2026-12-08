using System;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ProgressionLESSStorage
{
    // Adaptive Storage buildings redraw when restyled (Ideology styles, Vanilla Expanded texture variations) (inert without Adaptive Storage Framework)
    [StaticConstructorOnStartup]
    public static class AdaptiveStorageRestyleCompat
    {
        private sealed class Seen
        {
            public Graphic? graphic;
            public ThingStyleDef? style;
        }

        // Lifetime: the storage renderer; entries go when it is collected
        private static readonly ConditionalWeakTable<object, Seen> seen = new ConditionalWeakTable<object, Seen>();

        private static Func<object, Thing>? getParent;
        private static Func<object, bool>? getVisibleBaseGraphic;
        private static Action<object>? markBuildingGraphicsDirty;

        static AdaptiveStorageRestyleCompat()
        {
            Type? renderer = AccessTools.TypeByName("AdaptiveStorage.StorageRenderer");
            if (renderer == null)
            {
                return;
            }

            PropertyInfo? parent = AccessTools.Property(renderer, "Parent");
            PropertyInfo? visibleBaseGraphic = AccessTools.Property(renderer, "VisibleBaseGraphic");
            PropertyInfo? buildingGraphicsDirty = AccessTools.Property(renderer, "BuildingGraphicsDirty");
            MethodInfo? update = AccessTools.Method(renderer, "UpdateDirtyData");
            MethodInfo? styleGraphic = AccessTools.Method(renderer, "TryGetStyleGraphic");
            if (parent?.GetMethod == null || !typeof(Thing).IsAssignableFrom(parent.PropertyType) || visibleBaseGraphic?.GetMethod == null || buildingGraphicsDirty?.SetMethod == null || update == null || styleGraphic == null)
            {
                Log.Warning("[ProgressionLESS: Storage] Adaptive Storage Framework's renderer has changed; restyled storage keeps its old look.");
                return;
            }

            ParameterExpression instance = Expression.Parameter(typeof(object));
            UnaryExpression typed = Expression.Convert(instance, renderer);
            getParent = Expression.Lambda<Func<object, Thing>>(Expression.Convert(Expression.Property(typed, parent), typeof(Thing)), instance).Compile();
            getVisibleBaseGraphic = Expression.Lambda<Func<object, bool>>(Expression.Property(typed, visibleBaseGraphic), instance).Compile();
            markBuildingGraphicsDirty = Expression.Lambda<Action<object>>(Expression.Assign(Expression.Property(typed, buildingGraphicsDirty), Expression.Constant(true)), instance).Compile();
            var harmony = new Harmony("cruesoe.progressionlessstorage.adaptivestorage");
            harmony.Patch(update, prefix: new HarmonyMethod(typeof(AdaptiveStorageRestyleCompat), nameof(UpdateDirtyDataPrefix)));
            harmony.Patch(styleGraphic, postfix: new HarmonyMethod(typeof(AdaptiveStorageRestyleCompat), nameof(TryGetStyleGraphicPostfix)));
        }

        public static void UpdateDirtyDataPrefix(object __instance)
        {
            if (getParent!(__instance) is not Thing parent)
            {
                return;
            }

            Graphic graphic = parent.Graphic;
            ThingStyleDef style = parent.StyleDef;
            if (!seen.TryGetValue(__instance, out Seen? last))
            {
                seen.Add(__instance, new Seen { graphic = graphic, style = style });
            }
            else if (last.graphic == graphic && last.style == style)
            {
                return;
            }
            else
            {
                last.graphic = graphic;
                last.style = style;
            }

            markBuildingGraphicsDirty!(__instance);
        }

        // Draws a texture variation in place of the storage layers when the base graphic is hidden
        public static void TryGetStyleGraphicPostfix(object __instance, ref Graphic? __result)
        {
            if (__result != null || getParent!(__instance) is not Thing parent)
            {
                return;
            }

            string? defaultPath = parent.def.graphicData?.texPath;
            Graphic graphic = parent.Graphic;
            if (defaultPath == null || graphic?.path == null || graphic.path == defaultPath || getVisibleBaseGraphic!(__instance))
            {
                return;
            }

            __result = graphic;
        }
    }
}
