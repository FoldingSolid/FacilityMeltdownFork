using System;
using System.IO;
using UnityEngine;

namespace FacilityMeltdown;

internal sealed class CompanionAssets
{
    internal const int Inside = 0, Outside = 1, Ship = 2;
    const string Root = "assets/nuclearexplosion/companion/";
    internal readonly AudioClip[] Countdown = new AudioClip[3];
    internal readonly AudioClip[] Blast = new AudioClip[3];
    internal readonly AudioClip Warning;
    internal readonly GameObject Visual;

    CompanionAssets(AssetBundle bundle)
    {
        T Load<T>(string name) where T : UnityEngine.Object =>
            bundle.LoadAsset<T>(Root + name.ToLowerInvariant()) ?? throw new InvalidDataException("Missing " + name);

        Visual = Load<GameObject>("MeltdownExplosion.prefab");
        AudioClip LoadClip(string name)
        {
            var clip = Load<AudioClip>("Audio/" + name + ".ogg");
            if (!clip.LoadAudioData()) throw new InvalidDataException("Cannot load audio data for " + name);
            return clip;
        }

        Warning = LoadClip("Warning");
        string[] zones = { "Inside", "Outside", "Ship" };
        for (int i = 0; i < zones.Length; i++)
        {
            string prefix = "V2Adjusted_" + zones[i] + "Meltdown";
            Countdown[i] = LoadClip(prefix);
            Blast[i] = LoadClip(prefix + "_Explosion");
        }
    }

    internal static CompanionAssets TryLoad()
    {
        string path = Path.Combine(Path.GetDirectoryName(typeof(MeltdownPlugin).Assembly.Location), "facilitymeltdownfork");
        AssetBundle bundle = null;
        try
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Bundle file is absent.");
            bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null) throw new InvalidDataException("Unity could not open the bundle.");
            var assets = new CompanionAssets(bundle);
            bundle.Unload(false);
            MeltdownPlugin.logger.LogInfo("Loaded facilitymeltdownfork: one explosion prefab and seven audio clips.");
            return assets;
        }
        catch (Exception e)
        {
            if (bundle != null) bundle.Unload(true);
            MeltdownPlugin.logger.LogWarning($"Using original meltdown assets. Failed to load {path}: {e.Message}");
            return null;
        }
    }
}
