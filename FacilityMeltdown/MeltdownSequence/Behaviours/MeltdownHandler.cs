using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using FacilityMeltdown.API;
using FacilityMeltdown.Behaviours;
using FacilityMeltdown.Lang;
using FacilityMeltdown.Util;
using Dawn;
using GameNetcodeStuff;
using JetBrains.Annotations;
using Newtonsoft.Json.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.AI;
using UnityEngine.Experimental.AI;
using Random = UnityEngine.Random;

namespace FacilityMeltdown.MeltdownSequence.Behaviours;

public class MeltdownHandler : NetworkBehaviour
{
    public float TimeLeftUntilMeltdown => meltdownTimer;

    internal float Duration { get; private set; }

    public float Progress => Duration <= 0 ? 0 : Mathf.Clamp01(1 - (TimeLeftUntilMeltdown / Duration));

    static PlayerControllerB Player => GameNetworkManager.Instance.localPlayerController;
    internal static MeltdownHandler Instance { get; private set; }

    internal float meltdownTimer;
    bool meltdownStarted = false;
    bool detonated;
    bool eveningLightingChecked;
    internal LungProp causingLungProp;

    GameObject explosion, legacyShockwave;
    readonly List<GameObject> countdownWaves = new List<GameObject>();
    GameObject companionVisual;
    AudioSource[] locationMusic;
    readonly float[] mixWeights = new float[3];
    readonly bool[] musicStarted = new bool[3];
    float previousTimeLeft;
    float seekGain = 1f;
    bool pendingMusicSeek;

    [SerializeField]
    AudioSource meltdownMusic = null, warningSource = null;

    Vector3 effectOrigin => MeltdownMoonMapper.Instance.EffectOrigin;

    // This is intentionally implemented in the same per-behaviour form as the
    // current Facility Meltdown release. NetcodePatcher 3 generates a global
    // registration that v81 does not use for plugin-added NetworkBehaviours.
    void SendStartMeltdownRpc(int duration)
    {
        NetworkManager networkManager = NetworkManager;
        if (networkManager == null || !networkManager.IsListening)
            return;

        if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
        {
            ClientRpcParams clientRpcParams = default;
            FastBufferWriter bufferWriter = __beginSendClientRpc(3631067672u, clientRpcParams, RpcDelivery.Reliable);
            bufferWriter.WriteValueSafe(in duration, default);
            __endSendClientRpc(ref bufferWriter, 3631067672u, clientRpcParams, RpcDelivery.Reliable);
        }

        if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
        {
            __rpc_exec_stage = __RpcExecStage.Send;
            StartMeltdown(duration);
        }
    }

    void StartMeltdown(int duration)
    {
        if (Instance != null) return;
        Instance = this;

        Stopwatch timer = new Stopwatch();

        MeltdownPlugin.logger.LogInfo($"Beginning Meltdown Sequence! Countdown: {duration} seconds. I'd run if I were you!");

        timer.Start();
        MeltdownMoonMapper.EnsureMeltdownMoonMapper();
        MeltdownInteriorMapper.EnsureMeltdownInteriorMapper();


        if (MeltdownInteriorMapper.Instance == null) MeltdownPlugin.logger.LogError("WHAT. Just ensured that the interior mapper exists and it doesnt?!?");
        if (MeltdownMoonMapper.Instance == null) MeltdownPlugin.logger.LogError("WHAT. Just ensured that the moon mapper exists and it doesnt?!?");

        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"Ensuring data objects exist: {timer.ElapsedMilliseconds}ms");

        Duration = duration;
        meltdownTimer = Duration;
        if (MeltdownPlugin.companion != null)
            StartLocationMusic();
        MeltdownPlugin.LogVerbose($"Countdown: {duration}s, audio {(locationMusic == null ? "original" : "companion")}, volume {MeltdownPlugin.config.MusicVolume}%.");

        if (MeltdownPlugin.config.ShowCountdownTimer && !TryGetComponent<MeltdownCountdownTimer>(out _))
        {
            gameObject.AddComponent<MeltdownCountdownTimer>();
        }

        timer.Restart();

        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"Creating audio: {timer.ElapsedMilliseconds}ms");

        timer.Restart();
        #region EFFECTS
        StartCoroutine(
            MeltdownEffects.WithDelay(() =>
            {
                HUDManager.Instance.ReadDialogue(GetDialogue("meltdown.dialogue.start"));
            }, 5)
        );

        StartCoroutine(
            MeltdownEffects.WithDelay(
                MeltdownEffects.RepeatUntilEndOfMeltdown(
                    () => MeltdownEffects.WithRandomDelay(
                        () => MeltdownEffects.WarningAnnouncer(warningSource),
                        10,
                        15
                    ))
            , 10)
        );

        StartCoroutine(
            MeltdownEffects.RepeatUntilEndOfMeltdown(
                () => MeltdownEffects.WithRandomDelay(
                    MeltdownEffects.InsideParticleEffects,
                    10,
                    15
                ))
        );

        if (MeltdownPlugin.config.EmergencyLights)
        {
            try
            {
                List<(Light, Color)> originalLightColours = MeltdownEffects.SetupEmergencyLights();
                StartCoroutine(
                    MeltdownEffects.RepeatUntilEndOfMeltdown(
                        () =>
                        {
                            return MeltdownEffects.EmergencyLights(2, 5, originalLightColours);
                        }
                    )
                );
            }
            catch (Exception e)
            {
                MeltdownPlugin.logger.LogError($"Failed to set the emergency light colour: {e}");
            }
        }

        StartCoroutine(
            MeltdownEffects.RepeatUntilEndOfMeltdown(
                () =>
                {
                    return MeltdownEffects.WithRandomDelay(
                        () =>
                        {
                            SpawnCountdownShockwave();
                        }
                    , 5, 10);
                }
            )
        );

        StartCoroutine(
            MeltdownEffects.AtProgress(
                HUDManager.Instance.RadiationWarningHUD,
                .5f
            )
        );

        #endregion

        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"Starting effects: {timer.ElapsedMilliseconds}ms");

        if (GameNetworkManager.Instance.localPlayerController.IsServer)
        {
            SpawnEnemies();
        }

        timer.Restart();

        if (effectOrigin == Vector3.zero)
        {
            MeltdownPlugin.logger.LogError("Effect Origin is Vector3.Zero! We couldn't find the effect origin");
            HUDManager.Instance.DisplayGlobalNotification("Failed to find effect origin... Things will look broken.");
        }

        if (MeltdownPlugin.config.ScreenShake)
        {
            HUDManager.Instance.ShakeCamera(ScreenShakeType.VeryStrong);
            HUDManager.Instance.ShakeCamera(ScreenShakeType.Long);
        }
        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"Getting effect origin: {timer.ElapsedMilliseconds}ms");

        timer.Restart();
        MeltdownAPI.OnMeltdownStart();
        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"MeltdownAPI.OnMeltdownStart(): {timer.ElapsedMilliseconds}ms");
        meltdownStarted = true;
    }

    void SpawnEnemies()
    {
        Stopwatch timer = Stopwatch.StartNew();
        List<string> disallowed = MeltdownPlugin.config.GetDisallowedEnemies();
        List<SpawnableEnemyWithRarity> spawnProbibilities = RoundManager.Instance.currentLevel.Enemies.Where(enemy =>
        {
            if (enemy == null || enemy.enemyType == null)
            {
                MeltdownPlugin.logger.LogWarning("Ignoring an invalid enemy entry in the meltdown spawn pool.");
                return false;
            }

            return enemy.rarity > 0 && !EnemyCannotBeSpawned(enemy.enemyType) && !disallowed.Contains(enemy.enemyType.enemyName) && IsEnemyEligibleForMeltdown(enemy.enemyType);
        }).ToList();

        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"Filtering enemies: {timer.ElapsedMilliseconds}ms");

        timer.Restart();
        List<EnemyVent> avaliableVents = RoundManager.Instance.allEnemyVents.Where(vent =>
        {
            if (vent == null)
            {
                MeltdownPlugin.logger.LogWarning("Ignoring a null enemy vent during the meltdown sequence.");
                return false;
            }

            return !vent.occupied;
        }).ToList();
        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"Filtering vents: {timer.ElapsedMilliseconds}ms");
        timer.Restart();


        if (spawnProbibilities.Count == 0)
        {
            MeltdownPlugin.logger.LogWarning("No eligible enemies are available to spawn during the meltdown sequence.");
            return;
        }

        int spawnCount = Mathf.Min(MeltdownPlugin.config.MonsterSpawnAmount, avaliableVents.Count);
        System.Random spawnRandom = new System.Random(StartOfRound.Instance.randomMapSeed + 1923847);
        for (int i = 0; i < spawnCount; i++)
        {
            EnemyVent vent = avaliableVents[spawnRandom.Next(avaliableVents.Count)];
            avaliableVents.Remove(vent);
            SpawnableEnemyWithRarity enemy = spawnProbibilities[spawnRandom.Next(spawnProbibilities.Count)];

            RoundManager.Instance.currentEnemyPower += enemy.enemyType.PowerLevel;
            MeltdownPlugin.logger.LogInfo("Spawning a " + enemy.enemyType.enemyName + " during the meltdown sequence");
            vent.SpawnEnemy(enemy);
        }

        timer.Stop();
        MeltdownPlugin.logger.LogDebug($"Spawning enemies: {timer.ElapsedMilliseconds}ms");

        if (MeltdownPlugin.config.ScareBabyManeaters && causingLungProp != null)
        {
            foreach (CaveDwellerAI maneater in FindObjectsOfType<CaveDwellerAI>())
            {
                if (maneater.currentBehaviourStateIndex == 0)
                {
                    maneater.ScareBaby(causingLungProp.transform.position);
                }
            }
        }
    }

    bool IsEnemyEligibleForMeltdown(EnemyType enemyType)
    {
        DawnEnemyInfo dawnInfo = EnemyTypeExtensions.GetDawnInfo(enemyType);
        if (dawnInfo == null)
        {
            MeltdownPlugin.logger.LogWarning($"{enemyType.name} has no DawnEnemyInfo and will not spawn during the meltdown sequence.");
            return false;
        }

        return !dawnInfo.HasTag(MeltdownTags.NotSpawnable) && !dawnInfo.HasTag(Tags.Unimplemented);
    }

    public override void OnNetworkSpawn()
    {
        if (!MeltdownPlugin.loadedFully || !IsServer)
        {
            return;
        }

        MeltdownMoonMapper.EnsureMeltdownMoonMapper();
        MeltdownInteriorMapper.EnsureMeltdownInteriorMapper();

        if (effectOrigin == Vector3.zero)
        {
            MeltdownPlugin.logger.LogError("Effect origin is Vector3.zero; the meltdown will not start on this moon.");
            return;
        }

        int duration = MeltdownPlugin.config.MeltdownTime;
        MeltdownPlugin.logger.LogInfo($"Starting meltdown with host-configured duration: {duration} seconds.");
        SendStartMeltdownRpc(duration);
    }

    protected override void __initializeRpcs()
    {
        __registerRpc(3631067672u, __rpc_handler_3631067672, "StartMeltdownClientRpc");
        base.__initializeRpcs();
    }

    static void __rpc_handler_3631067672(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
    {
        if (target is not MeltdownHandler handler)
            return;

        NetworkManager networkManager = handler.NetworkManager;
        if (networkManager == null || !networkManager.IsListening)
            return;

        if (!reader.TryBeginRead(sizeof(int)))
        {
            MeltdownPlugin.logger.LogError("Meltdown start RPC was missing its duration.");
            return;
        }

        reader.ReadValueSafe(out int duration, default);

        handler.__rpc_exec_stage = __RpcExecStage.Execute;
        handler.SendStartMeltdownRpc(duration);
        handler.__rpc_exec_stage = __RpcExecStage.Send;
    }

    internal bool EnemyCannotBeSpawned(EnemyType type)
    {
        return type.spawningDisabled || type.numberSpawned >= type.MaxCount;
    }

    internal static DialogueSegment[] GetDialogue(string translation)
    {
        JArray translatedDialogue = LangParser.GetTranslationSet(translation);
        DialogueSegment[] dialogue = new DialogueSegment[translatedDialogue.Count];
        for (int i = 0; i < translatedDialogue.Count; i++)
        {
            dialogue[i] = new DialogueSegment
            {
                bodyText = ((string)translatedDialogue[i]).Replace("<meltdown_time>", ((Instance?.Duration ?? MeltdownPlugin.config.MeltdownTime) / 60f)
                    .ToString("0.#", CultureInfo.InvariantCulture)),
                speakerText = "meltdown.dialogue.speaker".Translate()
            };
        }
        return dialogue;
    }
    void SpawnCountdownShockwave()
    {
        Vector3 origin = effectOrigin;
        var companionPrefab = MeltdownPlugin.companion?.Visual;
        Transform wavePrefab = companionPrefab != null
            ? companionPrefab.transform.Find("BigShockWave")
            : null;

        if (wavePrefab == null || !wavePrefab.TryGetComponent<ParticleSystemRenderer>(out _))
        {
            var legacyPrefab = MeltdownPlugin.assets.shockwavePrefab;
            if (legacyShockwave != null)
                Destroy(legacyShockwave);
            legacyShockwave = Instantiate(legacyPrefab, origin, legacyPrefab.transform.rotation);
            return;
        }

        var wave = new GameObject("FacilityMeltdownCountdownShockwave");
        wave.transform.position = origin;
        var waveInstance = Instantiate(wavePrefab, wave.transform, false);
        var particles = waveInstance.GetComponent<ParticleSystem>();
        wave.AddComponent<Shockwave>();
        countdownWaves.Add(wave);
        StartCoroutine(CleanUpCountdownWave(wave, particles));
    }

    IEnumerator CleanUpCountdownWave(GameObject wave, ParticleSystem particles)
    {
        yield return null;
        while (particles && particles.IsAlive(true))
            yield return null;

        countdownWaves.Remove(wave);
        if (wave)
            Destroy(wave);
    }

    void OnDisable()
    {
        if (Instance != this) return;

        MeltdownPlugin.logger.LogInfo("Cleaning up MeltdownHandler.");

        Instance = null;
        if (explosion != null)
            Destroy(explosion);
        if (companionVisual != null)
            Destroy(companionVisual);
        StopLocationMusic();
        if (legacyShockwave != null)
            Destroy(legacyShockwave);
        foreach (var wave in countdownWaves)
        {
            if (wave)
                Destroy(wave);
        }
        countdownWaves.Clear();

        if (!meltdownStarted)
        {
            MeltdownPlugin.logger.LogError("MeltdownHandler was disabled without starting a meltdown, a client most likely failed the MeltdownReadyCheck. If you are going to report this make sure to provide ALL client logs.");
        }
    }

    void Update()
    {
        if (!meltdownStarted) return;
        if (HasExplosionOccured()) return;
        StartOfRound shipManager = StartOfRound.Instance;

        meltdownTimer -= Time.deltaTime;
        if (!eveningLightingChecked && meltdownTimer <= 3f)
        {
            eveningLightingChecked = true;
            MeltdownEveningLighting.Begin(TimeOfDay.Instance, meltdownTimer);
        }

        float volume = MeltdownPlugin.config.MusicVolume / 100f;
        bool audible = Player.isInsideFactory || MeltdownPlugin.config.MusicPlaysOutside;
        if (locationMusic != null)
            UpdateLocationMusic(audible ? volume : 0f);
        else
            meltdownMusic.volume = audible ? volume : 0f;

        if (meltdownTimer <= 3 && !shipManager.shipIsLeaving)
        {
            StartCoroutine(ShipTakeOff());
        }

        if (meltdownTimer <= 0)
        {
            meltdownMusic.Stop();
            StopLocationMusic();
            if (locationMusic != null) warningSource.Stop();

            GameObject explosionPrefab = MeltdownMoonMapper.Instance.explosionPrefab;
            detonated = true;
            if (explosionPrefab == null && MeltdownPlugin.companion != null)
            {
                // The damage radius scales its own transform every frame. Keep the VFX at authored scale.
                explosion = new GameObject("FacilityMeltdownBlast");
                explosion.transform.position = effectOrigin;
                explosion.AddComponent<FacilityExplosionHandler>();
                var visual = MeltdownPlugin.companion.Visual;
                companionVisual = Instantiate(visual, effectOrigin, visual.transform.rotation);
                StartCoroutine(CleanUpVisual(companionVisual));
                PlayBlast();
                PlayPrefabDetonationAudio(companionVisual);
                return;
            }

            if (explosionPrefab == null)
                explosionPrefab = MeltdownPlugin.assets.facilityExplosionPrefab;
            MeltdownPlugin.LogVerbose($"Detonation at {effectOrigin}, prefab {explosionPrefab.name}, camera shake {MeltdownPlugin.config.ScreenShake}.");
            explosion = Instantiate(explosionPrefab, effectOrigin, explosionPrefab.transform.rotation);
            if (!explosion.TryGetComponent<FacilityExplosionHandler>(out var _))
            {
                explosion.AddComponent<FacilityExplosionHandler>();
            }
            // A moon override can supply its own detonation sound.
            if (MeltdownPlugin.companion != null &&
                !explosion.GetComponentsInChildren<AudioSource>().Any(source => source.enabled && source.clip && (source.playOnAwake || source.isPlaying)))
                PlayBlast();
        }
    }

    static int ListenerZone => Player.isInHangarShipRoom ? CompanionAssets.Ship :
    Player.isInsideFactory ? CompanionAssets.Inside : CompanionAssets.Outside;

    void StartLocationMusic()
    {
        var clips = MeltdownPlugin.companion.Countdown;
        locationMusic = new AudioSource[clips.Length];
        mixWeights[ListenerZone] = 1f;
        previousTimeLeft = meltdownTimer;
        for (int i = 0; i < clips.Length; i++)
        {
            var source = i == 0 ? meltdownMusic : meltdownMusic.gameObject.AddComponent<AudioSource>();
            source.Stop();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = meltdownMusic.outputAudioMixerGroup;
            source.clip = clips[i];
            locationMusic[i] = source;
        }
    }

    void UpdateLocationMusic(float volume)
    {
        // On early departure, silence the old passage before seeking all three mixes.
        if (Mathf.Abs(previousTimeLeft - Time.deltaTime - meltdownTimer) > 0.1f)
            pendingMusicSeek = true;
        previousTimeLeft = meltdownTimer;
        float fadeSeconds = pendingMusicSeek ? 0.18f : 0.30f;
        seekGain = Mathf.MoveTowards(seekGain, pendingMusicSeek ? 0f : 1f, Time.deltaTime / fadeSeconds);
        bool seekNow = pendingMusicSeek && seekGain == 0f;
        if (seekNow) pendingMusicSeek = false;
        int zone = ListenerZone;
        for (int i = 0; i < locationMusic.Length; i++)
        {
            var source = locationMusic[i];
            mixWeights[i] = Mathf.MoveTowards(mixWeights[i], i == zone ? 1f : 0f, Time.deltaTime / 0.3f);
            source.volume = mixWeights[i] * volume * seekGain;
            float offset = MeltdownPlugin.companion.Countdown[i].length - meltdownTimer;
            if (offset < 0 || meltdownTimer <= 0 || (musicStarted[i] && !seekNow)) continue;
            if (!musicStarted[i])
            {
                source.Play();
                musicStarted[i] = true;
            }
            if (source.clip && offset < source.clip.length)
                source.time = offset;
        }
    }

    void StopLocationMusic()
    {
        if (locationMusic == null) return;
        foreach (var source in locationMusic)
            if (source) source.Stop();
    }

    void PlayPrefabDetonationAudio(GameObject visual)
    {
        const float shockwaveDelay = 5f;

        Transform audioRoot = visual.transform.Find("DetonationAudio");
        if (audioRoot == null)
            return; // An older bundle can still play its LethalResonance clip.

        var explosion = audioRoot.Find("Explosion")?.GetComponent<AudioSource>();
        var shockwave = audioRoot.Find("Distant")?.GetComponent<AudioSource>();

        if (!explosion || !explosion.clip || !shockwave || !shockwave.clip)
        {
            MeltdownPlugin.logger.LogWarning(
                "DetonationAudio needs an Explosion and a Distant AudioSource with clips assigned.");
            return;
        }

        // Let both clips finish even if the visual is cleaned up during ship departure.
        audioRoot.SetParent(null, true);

        float volume = MeltdownPlugin.config.MusicVolume / 100f;
        var mixer = meltdownMusic.outputAudioMixerGroup;
        explosion.volume *= volume;
        shockwave.volume *= volume;
        shockwave.gameObject.AddComponent<DistantGain>();
        explosion.outputAudioMixerGroup = mixer;
        shockwave.outputAudioMixerGroup = mixer;

        double detonationTime = AudioSettings.dspTime;
        double distantStart = detonationTime + shockwaveDelay;

        explosion.Play();
        shockwave.PlayScheduled(distantStart);

        var geiger = audioRoot.gameObject.AddComponent<ShipGeigerAudio>();
        geiger.Begin(mixer, volume, detonationTime);

        float audioLifetime = Mathf.Max(explosion.clip.length, shockwaveDelay + shockwave.clip.length);
        audioLifetime = Mathf.Max(audioLifetime, ShipGeigerAudio.Duration);
        Destroy(audioRoot.gameObject, audioLifetime + 0.1f);
    }

    void PlayBlast()
    {
        // Detached so ship departure/handler cleanup does not cut off the tail.
        var audio = new GameObject("MeltdownDetonation");
        var source = audio.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = meltdownMusic.outputAudioMixerGroup;
        source.spatialBlend = 0f;
        source.volume = MeltdownPlugin.config.MusicVolume / 100f;
        source.clip = MeltdownPlugin.companion.Blast[ListenerZone];
        source.Play();
        Destroy(audio, source.clip.length + 0.1f);
    }

    static IEnumerator CleanUpVisual(GameObject visual)
    {
        var particles = visual.GetComponent<ParticleSystem>();
        yield return null;
        while (visual && particles && particles.IsAlive(true))
            yield return null;
        if (visual) Destroy(visual);
    }

    IEnumerator ShipTakeOff()
    {
        StartOfRound shipManager = StartOfRound.Instance;
        shipManager.shipLeftAutomatically = true;
        shipManager.shipIsLeaving = true;

        HUDManager.Instance.ReadDialogue(GetDialogue("meltdown.dialogue.shiptakeoff"));

        yield return new WaitForSeconds(3f); // Wait for explosion
        yield return new WaitForSeconds(3f);
        HUDManager.Instance.shipLeavingEarlyIcon.enabled = false;
        StartMatchLever startMatchLever = FindObjectOfType<StartMatchLever>();
        startMatchLever.triggerScript.animationString = "SA_PushLeverBack";
        startMatchLever.leverHasBeenPulled = false;
        startMatchLever.triggerScript.interactable = false;
        startMatchLever.leverAnimatorObject.SetBool("pullLever", false);
        shipManager.ShipLeave();
        yield return new WaitForSeconds(1.5f);
        if (GameNetworkManager.Instance.localPlayerController.isPlayerDead)
        {
            shipManager.SetSpectateCameraToGameOverMode(true, null);
            GameNetworkManager.Instance.localPlayerController.SetSpectatedPlayerEffects(true);
        }
        yield return new WaitForSeconds(1f);

        yield return new WaitForSeconds(9.5f);

        yield break;
    }

    public bool HasExplosionOccured()
    {
        return detonated;
    }
}

internal sealed class ShipGeigerAudio : MonoBehaviour
{
    private const float HoldSeconds = 10f;
    private const float FadeSeconds = 10f;
    internal const float Duration = HoldSeconds + FadeSeconds;

    internal void Begin(AudioMixerGroup mixer, float volume, double detonationTime)
    {
        var first = CreateSource(mixer, volume);
        var second = CreateSource(mixer, volume);

        double endTime = detonationTime + Duration;
        StartCoroutine(PlayGeiger(first, second, volume, detonationTime, endTime, FadeSeconds));
    }

    private AudioSource CreateSource(AudioMixerGroup mixer, float volume)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.outputAudioMixerGroup = mixer;
        source.volume = volume;
        source.spatialBlend = 0f;
        return source;
    }

    private static AudioClip PickClip()
    {
        return Random.value < 0.5f
            ? MeltdownPlugin.assets.mediumRadiation
            : MeltdownPlugin.assets.highRadiation;
    }

    private static IEnumerator PlayGeiger(
        AudioSource first,
        AudioSource second,
        float volume,
        double detonationTime,
        double endTime,
        double fadeSeconds)
    {
        first.clip = PickClip();
        first.Play();

        // Queue the next clip on the other source before the current one ends.
        var nextSource = second;
        double nextStart = detonationTime + first.clip.length;
        double queueAfter = detonationTime;

        while (AudioSettings.dspTime < endTime)
        {
            double now = AudioSettings.dspTime;

            if (now >= queueAfter && nextStart < endTime)
            {
                var clip = PickClip();
                nextSource.clip = clip;
                nextSource.PlayScheduled(nextStart);

                if (nextStart + clip.length > endTime)
                    nextSource.SetScheduledEndTime(endTime);

                queueAfter = nextStart;
                nextStart += clip.length;
                nextSource = nextSource == first ? second : first;
            }

            float gain = Mathf.Clamp01((float)((endTime - now) / fadeSeconds));
            first.volume = volume * gain;
            second.volume = volume * gain;
            yield return null;
        }

        first.Stop();
        second.Stop();
    }
}

internal sealed class DistantGain : MonoBehaviour
{
    private const float Gain = 2f;

    private void OnAudioFilterRead(float[] data, int channels)
    {
        for (int i = 0; i < data.Length; i++)
            data[i] *= Gain;
    }
}
