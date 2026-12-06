using FacilityMeltdown.MeltdownSequence.Behaviours;
using HarmonyLib;

namespace FacilityMeltdown.Patches;

[HarmonyPatch(typeof(TimeOfDay), "MoveTimeOfDay")]
internal static class TimeOfDayPatch
{
    [HarmonyPostfix]
    static void ApplyMeltdownEvening(TimeOfDay __instance)
    {
        var sun = __instance.sunAnimator;
        if (sun && sun.TryGetComponent<MeltdownEveningLighting>(out var lighting))
            lighting.ApplyEveningLighting();
    }
}