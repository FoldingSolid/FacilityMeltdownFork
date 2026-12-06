using UnityEngine;

namespace FacilityMeltdown.MeltdownSequence.Behaviours;

internal sealed class MeltdownEveningLighting : MonoBehaviour
{
    private static readonly int TimeOfDayParameter = Animator.StringToHash("timeOfDay");

    private TimeOfDay clock;
    private Animator sun;
    private float startingValue;
    private float targetValue;
    private float startTime;
    private float fadeSeconds;

    internal static void Begin(TimeOfDay clock, float secondsUntilDetonation)
    {
        if (!clock || !clock.sunAnimator || clock.numberOfHours <= 0)
            return;

        const float hoursFromSixAmToElevenPm = 17f;
        float elevenPm = hoursFromSixAmToElevenPm / clock.numberOfHours;

        if (clock.normalizedTimeOfDay >= elevenPm)
            return;

        var sun = clock.sunAnimator;
        if (sun.GetComponent<MeltdownEveningLighting>())
            return;

        var effect = sun.gameObject.AddComponent<MeltdownEveningLighting>();
        effect.clock = clock;
        effect.sun = sun;
        effect.startingValue = sun.GetFloat(TimeOfDayParameter);
        effect.targetValue = Mathf.Clamp(elevenPm, 0f, 0.99f);
        effect.startTime = Time.time;
        effect.fadeSeconds = Mathf.Max(0f, secondsUntilDetonation);
    }

    private void LateUpdate()
    {
        var round = StartOfRound.Instance;
        if (!round || round.inShipPhase || !clock || !sun || clock.sunAnimator != sun)
        {
            Destroy(this);
            return;
        }

        if (clock.normalizedTimeOfDay >= targetValue)
        {
            Destroy(this);
            return;
        }

        // Keep driving the fade during takeoff if normal clock updates stop.
        ApplyEveningLighting();
    }

    internal void ApplyEveningLighting()
    {
        float progress = fadeSeconds > 0f
            ? Mathf.Clamp01((Time.time - startTime) / fadeSeconds)
            : 1f;

        sun.SetFloat(
            TimeOfDayParameter,
            Mathf.SmoothStep(startingValue, targetValue, progress));
    }

    private void OnDisable()
    {
        if (clock && sun && clock.sunAnimator == sun)
        {
            sun.SetFloat(
                TimeOfDayParameter,
                Mathf.Clamp(clock.normalizedTimeOfDay, 0f, 0.99f));
        }
    }
}