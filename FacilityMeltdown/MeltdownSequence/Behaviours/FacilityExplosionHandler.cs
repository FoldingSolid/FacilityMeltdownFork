using GameNetcodeStuff;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace FacilityMeltdown.MeltdownSequence.Behaviours
{
    internal class FacilityExplosionHandler : MonoBehaviour
    {
        PlayerControllerB player;
        float size, time;
        private readonly HashSet<EnemyAI> enemiesHit = new HashSet<EnemyAI>();

        LocalVolumetricFog internalFog;

        void Awake()
        {
            player = GameNetworkManager.Instance.localPlayerController;

            // Some moon-specific explosion prefabs place the fog on a child object.
            // It is cosmetic, so continue safely if the prefab does not include it.
            internalFog = GetComponentInChildren<LocalVolumetricFog>(true);
            if (internalFog == null && MeltdownPlugin.companion == null)
            {
                MeltdownPlugin.logger.LogWarning("Explosion prefab has no volumetric fog; continuing without the expanding fog effect.");
            }

            if (MeltdownPlugin.config.ScreenShake)
            {
                StartCoroutine(ShakeDuringDetonation());
            }

            ApplyBlastToEnemies(outside: false);

            if (!player.isPlayerDead && player.isInsideFactory)
            {
                if (player.isInElevator)
                {
                    MeltdownPlugin.logger.LogWarning("Player is inside ship and facility at the same time!! Did you teleport out? Aborting kill");
                    return;
                }
                KillPlayer();
            }
        }

        private void ApplyBlastToEnemies(bool outside)
        {
            var round = RoundManager.Instance;
            if (!round)
                return;

            var enemies = round.SpawnedEnemies;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var enemy = enemies[i];
                if (!enemy || !enemy.IsSpawned || !enemy.IsOwner || enemy.isEnemyDead)
                    continue;

                if (enemy.isOutside != outside || !enemy.enemyType)
                    continue;

                if (outside && Vector3.Distance(transform.position, enemy.transform.position) >= size)
                    continue;

                // Use the normal death behavior when the enemy supports it.
                // Otherwise, request removal only if its type allows destruction.
                bool destroy = !enemy.enemyType.canDie;
                if (destroy && !enemy.enemyType.canBeDestroyed)
                    continue;

                if (enemiesHit.Add(enemy))
                    enemy.KillEnemyOnOwnerClient(destroy);
            }
        }

        private IEnumerator ShakeDuringDetonation()
        {
            var interval = new WaitForSeconds(1f);

            HUDManager.Instance.ShakeCamera(ScreenShakeType.VeryStrong);

            for (int repeat = 0; repeat < 5; repeat++)
            {
                yield return interval;
                HUDManager.Instance.ShakeCamera(ScreenShakeType.VeryStrong);
            }
        }

        void Update()
        {
            time += Time.deltaTime * 10;
            size = TimeToSize(time);
            ApplyBlastToEnemies(outside: true);

            transform.localScale = Vector3.one * size;
            if (internalFog != null)
            {
                internalFog.parameters.size = Vector3.one * size * 1.25f;
            }

            if (!ShouldIgnorePlayer() && PlayerIsInsideFireball())
            {
                player.KillPlayer(Vector3.zero, false, CauseOfDeath.Blast);
            }
        }

        void KillPlayer()
        {
            player.KillPlayer(Vector3.zero, false, CauseOfDeath.Blast);
        }

        bool PlayerIsInsideFireball()
        {
            return Vector3.Distance(transform.position, player.transform.position) < size;
        }

        bool ShouldIgnorePlayer()
        {
            return player.isPlayerDead || player.isInElevator && StartOfRound.Instance.shipIsLeaving;
        }

        float TimeToSize(float time)
        {
            return Mathf.Log(time) + 3 + 2 * time;
        }
    }
}
