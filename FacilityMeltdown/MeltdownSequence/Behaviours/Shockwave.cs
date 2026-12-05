using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FacilityMeltdown.Util;
using GameNetcodeStuff;
using UnityEngine;

namespace FacilityMeltdown.MeltdownSequence.Behaviours
{
    public class Shockwave : MonoBehaviour
    {
        bool localPlayerCameraShake = false;
        float size = 0;

        AudioSource sound;
        Renderer waveRenderer;
        bool scaleLegacyMesh;

        void Awake()
        {
            sound = gameObject.AddComponent<AudioSource>();
            sound.clip = MeltdownPlugin.assets.shockwave;
            sound.spatialBlend = 0;
            sound.loop = false;

            waveRenderer = GetComponent<Renderer>();
            scaleLegacyMesh = waveRenderer != null;

            if (!scaleLegacyMesh)
                waveRenderer = GetComponentInChildren<ParticleSystemRenderer>();
        }

        void Update()
        {
            PlayerControllerB player = GameNetworkManager.Instance.localPlayerController;

            size += Time.deltaTime * 50f;

            if (scaleLegacyMesh)
                transform.localScale = Vector3.one * size;

            if (player.isInsideFactory)
            {
                waveRenderer.enabled = false;
            }
            else
            {
                waveRenderer.enabled = true;
                if (PlayerIsInsideShockwave() && !localPlayerCameraShake && MeltdownPlugin.config.ScreenShake)
                {
                    ScreenShake();
                    localPlayerCameraShake = true;
                    sound.Play();
                }
            }
        }

        void ScreenShake()
        {
            HUDManager.Instance.ShakeCamera(ScreenShakeType.Big);
        }

        internal bool PlayerIsInsideShockwave()
        {
            return Vector3.Distance(transform.position, GameNetworkManager.Instance.localPlayerController.transform.position) <= size;
        }
    }
}
