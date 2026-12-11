using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace StormFlyAscent.Tests.EditMode
{
    public class CoreGameplayTests
    {
        private readonly List<GameObject> createdObjects = new List<GameObject>();
        private float originalTimeScale;
        private int savedCoins;
        private bool hadCoinsKey;

        [SetUp]
        public void SetUp()
        {
            originalTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            PlayerDetectionUtility.ClearCache();

            hadCoinsKey = PlayerPrefs.HasKey("PlayerCoins");
            savedCoins = PlayerPrefs.GetInt("PlayerCoins", 0);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = originalTimeScale;
            PlayerDetectionUtility.ClearCache();

            foreach (GameObject go in createdObjects)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }
            createdObjects.Clear();

            if (hadCoinsKey)
                PlayerPrefs.SetInt("PlayerCoins", savedCoins);
            else
                PlayerPrefs.DeleteKey("PlayerCoins");
            PlayerPrefs.Save();
        }

        private GameObject Track(GameObject go)
        {
            createdObjects.Add(go);
            return go;
        }

        [Test]
        public void ObstacleManager_TracksComboScoreAndGameOver()
        {
            ObstacleManager manager = Track(new GameObject("ObstacleManager")).AddComponent<ObstacleManager>();
            RingObstacle ring = Track(new GameObject("Ring")).AddComponent<RingObstacle>();
            ring.pointValue = 10;

            manager.useComboSystem = true;
            manager.comboThreshold = 3;
            manager.maxComboMultiplier = 5f;
            manager.maxFailures = 3;
            manager.useGameOverSystem = true;

            // 1st & 2nd passes: 1.0x -> 10 pts each
            manager.OnObstaclePassed(ring, true);
            manager.OnObstaclePassed(ring, true);
            Assert.AreEqual(1f, manager.GetComboMultiplier(), 0.001f);
            Assert.AreEqual(20, manager.GetStats().score);

            // 3rd pass reaches comboThreshold -> 1.0x; 4th pass -> 1.5x (15 pts)
            manager.OnObstaclePassed(ring, true);
            manager.OnObstaclePassed(ring, true);
            Assert.AreEqual(1.5f, manager.GetComboMultiplier(), 0.001f);
            Assert.AreEqual(45, manager.GetStats().score);

            // Failure resets combo and increments failure count until maxFailures triggers GameOver
            manager.OnObstaclePassed(ring, false);
            Assert.AreEqual(1f, manager.GetComboMultiplier(), 0.001f);
            Assert.IsFalse(manager.IsGameOver);

            manager.OnObstaclePassed(ring, false);
            Assert.IsFalse(manager.IsGameOver);

            manager.OnObstaclePassed(ring, false);
            Assert.IsTrue(manager.IsGameOver);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);

            // ResetStats clears GameOver and counters
            manager.ResetStats();
            var stats = manager.GetStats();
            Assert.IsFalse(manager.IsGameOver);
            Assert.AreEqual(0, stats.total);
            Assert.AreEqual(0, stats.success);
            Assert.AreEqual(0, stats.failed);
            Assert.AreEqual(0, stats.score);
        }

        [Test]
        public void PlayerDetectionUtility_DetectsPlayerAndRejectsNearbyNonPlayer()
        {
            GameObject playerRoot = Track(new GameObject("PlayerRoot"));
            playerRoot.tag = "Player";
            BoxCollider rootCollider = playerRoot.AddComponent<BoxCollider>();

            GameObject playerChild = Track(new GameObject("PlayerChild"));
            playerChild.transform.SetParent(playerRoot.transform);
            BoxCollider childCollider = playerChild.AddComponent<BoxCollider>();

            Assert.IsTrue(PlayerDetectionUtility.IsPlayer(rootCollider, out Transform detectedRoot));
            Assert.AreEqual(playerRoot.transform, detectedRoot);

            Assert.IsTrue(PlayerDetectionUtility.IsPlayer(childCollider, out Transform detectedChild));
            Assert.AreEqual(playerRoot.transform, detectedChild);

            // Nearby untagged obstacle/environment collider must NOT be treated as the player
            GameObject nearbyObstacle = Track(new GameObject("NearbyObstacle"));
            nearbyObstacle.transform.position = playerRoot.transform.position + Vector3.one;
            BoxCollider nearbyCollider = nearbyObstacle.AddComponent<BoxCollider>();

            Assert.IsFalse(PlayerDetectionUtility.IsPlayer(nearbyCollider, out Transform shouldBeNull));
            Assert.IsNull(shouldBeNull);

            // CoreMovementController component detection (even when untagged)
            PlayerDetectionUtility.ClearCache();
            GameObject movementPlayer = Track(new GameObject("MovementPlayer"));
            movementPlayer.AddComponent<CoreMovementController>();
            BoxCollider movementCollider = movementPlayer.AddComponent<BoxCollider>();

            Assert.IsTrue(PlayerDetectionUtility.IsPlayer(movementCollider, out Transform detectedMovement));
            Assert.AreEqual(movementPlayer.transform, detectedMovement);
        }

        [Test]
        public void ObstacleMovement_DiagonalIsSymmetricAndCircularTracesCircle()
        {
            ObstacleMovement movement = Track(new GameObject("MovingObstacle")).AddComponent<ObstacleMovement>();
            movement.moveDistance = 4f;
            movement.circularRadius = 3f;

            movement.movementType = ObstacleMovement.MovementType.DiagonalOscillate;
            Vector3 diag = movement.EvaluateOffset(Mathf.PI * 0.25f);
            Assert.AreEqual(diag.x, diag.y, 0.0001f);
            Assert.AreEqual(0f, diag.z, 0.0001f);
            Assert.Greater(Mathf.Abs(diag.x), 0.1f);

            movement.movementType = ObstacleMovement.MovementType.Circular;
            Vector3 circ = movement.EvaluateOffset(1.23f);
            float radiusSq = circ.x * circ.x + circ.y * circ.y;
            Assert.AreEqual(9f, radiusSq, 0.001f);
        }

        [Test]
        public void ObjectPool_WarmsReusesAndSkipsDestroyedPooledObjects()
        {
            ObjectPool pool = Track(new GameObject("Pool")).AddComponent<ObjectPool>();

            // Verify WarmPool(prefab) overload uses defaultPoolSize
            GameObject defaultPrefab = Track(new GameObject("DefaultSizedPrefab"));
            defaultPrefab.SetActive(false);
            pool.WarmPool(defaultPrefab);
            GameObject defaultItem = Track(pool.Get(defaultPrefab));
            Assert.IsNotNull(defaultItem);
            Assert.IsTrue(defaultItem.activeSelf);

            // Verify exact FIFO reuse & destroyed-object safety with pool size 1
            GameObject prefab = Track(new GameObject("TestVFXPrefab"));
            prefab.SetActive(false);

            pool.WarmPool(prefab, 1);
            GameObject first = Track(pool.Get(prefab, Vector3.one, Quaternion.identity));
            Assert.IsNotNull(first);
            Assert.IsTrue(first.activeSelf);

            pool.Return(first);
            Assert.IsFalse(first.activeSelf);

            GameObject reused = Track(pool.Get(prefab));
            Assert.AreSame(first, reused);

            // Return and simulate external destruction of pooled instance
            pool.Return(reused);
            Object.DestroyImmediate(reused);

            // Next Get must skip the destroyed reference and return a valid instance
            GameObject replacement = Track(pool.Get(prefab));
            Assert.IsNotNull(replacement);
            Assert.IsTrue(replacement.activeSelf);
        }

        [Test]
        public void ObstacleSpawnerSimple_ReachableOffsetClampsStepAndBounds()
        {
            Vector2 lateralRange = new Vector2(-3.5f, 3.5f);
            Vector2 verticalRange = new Vector2(-0.5f, 5.5f);

            // Large upward/rightward jump from (0, 2.5) must clamp to max step delta
            Vector2 stepped = ObstacleSpawnerSimple.ClampReachableOffset(
                new Vector2(0f, 2.5f),
                new Vector2(20f, 20f),
                lateralRange,
                verticalRange,
                4.5f,
                3.0f
            );
            Assert.LessOrEqual(stepped.x, 3.5f);
            Assert.LessOrEqual(stepped.y, 5.5f);
            Assert.AreEqual(3.5f, stepped.x, 0.001f);
            Assert.AreEqual(5.5f, stepped.y, 0.001f);

            // Step smaller than bounds must clamp exactly to maxStep from previous
            Vector2 stepLimited = ObstacleSpawnerSimple.ClampReachableOffset(
                new Vector2(-2f, 1f),
                new Vector2(3f, 5f),
                lateralRange,
                verticalRange,
                2.0f,
                1.5f
            );
            Assert.AreEqual(0f, stepLimited.x, 0.001f);
            Assert.AreEqual(2.5f, stepLimited.y, 0.001f);
        }

        [Test]
        public void ObjectPool_ReturnNullAndDestroyedObjectDoesNotThrow()
        {
            ObjectPool pool = Track(new GameObject("SafePool")).AddComponent<ObjectPool>();
            Assert.DoesNotThrow(() => pool.Return(null));

            GameObject prefab = Track(new GameObject("TempPrefab"));
            prefab.SetActive(false);
            GameObject instance = pool.Get(prefab);
            Object.DestroyImmediate(instance);

            Assert.DoesNotThrow(() => pool.Return(instance));
        }

        [Test]
        public void ObstacleManager_StormSurgeChargesActivatesAndShieldSavesLife()
        {
            ObstacleManager manager = Track(new GameObject("ObstacleManager")).AddComponent<ObstacleManager>();
            RingObstacle ring = Track(new GameObject("Ring")).AddComponent<RingObstacle>();
            ring.pointValue = 10;
            manager.maxFailures = 3;
            manager.ApplyBirdPerk(BirdPerkType.StartWithShield);

            Assert.IsTrue(manager.HasStormShield);
            int startLives = manager.RemainingLives;

            // First failure consumes shield instead of losing a life
            manager.OnObstaclePassed(ring, false);
            Assert.IsFalse(manager.HasStormShield);
            Assert.AreEqual(startLives, manager.RemainingLives);

            // Second failure loses a life cleanly
            manager.OnObstaclePassed(ring, false);
            Assert.AreEqual(startLives - 1, manager.RemainingLives);

            // Storm charge accumulates and triggers Storm Surge (2x score) at 1.0
            manager.AddStormCharge(0.5f);
            Assert.IsFalse(manager.IsStormSurgeActive);
            Assert.AreEqual(0.5f, manager.StormCharge, 0.001f);

            manager.AddStormCharge(0.5f);
            Assert.IsTrue(manager.IsStormSurgeActive);
            Assert.AreEqual(1f, manager.StormCharge, 0.001f);

            int beforeScore = manager.GetStats().score;
            manager.OnObstaclePassed(ring, true);
            Assert.AreEqual(beforeScore + 20, manager.GetStats().score);
        }

        [Test]
        public void ObstacleManager_PentatonicPitchMonotonicallyIncreases()
        {
            float prev = ObstacleManager.GetPentatonicPitch(0);
            Assert.AreEqual(1f, prev, 0.0001f);

            for (int step = 1; step <= 8; step++)
            {
                float current = ObstacleManager.GetPentatonicPitch(step);
                Assert.Greater(current, prev);
                prev = current;
            }

            Assert.AreEqual(ObstacleManager.GetPentatonicPitch(8), ObstacleManager.GetPentatonicPitch(20), 0.0001f);
        }

        [Test]
        public void ObstacleManager_CollectCoinAndRestoreHeartUpdateState()
        {
            ObstacleManager manager = Track(new GameObject("ObstacleManager")).AddComponent<ObstacleManager>();
            RingObstacle ring = Track(new GameObject("Ring")).AddComponent<RingObstacle>();
            manager.maxFailures = 5;
            manager.ApplyBirdPerk(BirdPerkType.ExtraHeart);
            Assert.AreEqual(6, manager.MaxFailures);

            manager.CollectCoin(3);
            Assert.AreEqual(3, manager.SessionCoinsEarned);
            Assert.AreEqual(15, manager.GetStats().score);
            Assert.Greater(manager.StormCharge, 0f);

            // Lose 1 heart then restore it via HeartRestore logic
            manager.OnObstaclePassed(ring, false);
            Assert.AreEqual(5, manager.RemainingLives);
            manager.RestoreHeart();
            Assert.AreEqual(6, manager.RemainingLives);

            // Restoring at full lives must stay clamped at MaxFailures
            manager.RestoreHeart();
            Assert.AreEqual(6, manager.RemainingLives);
        }

        [Test]
        public void CoreMovementController_ShapeInputAppliesDeadZoneNormalizationAndCurve()
        {
            // Inside deadzone zeroes out micro drift
            Assert.AreEqual(Vector2.zero, CoreMovementController.ShapeInput(new Vector2(0.04f, -0.04f), 0.07f, 1.35f));

            // Full diagonal input (1, 1) normalizes cleanly to magnitude 1 (no 1.41x diagonal boost)
            Vector2 diag = CoreMovementController.ShapeInput(new Vector2(1f, 1f), 0.07f, 1.35f);
            Assert.AreEqual(1f, diag.magnitude, 0.001f);
            Assert.AreEqual(diag.x, diag.y, 0.001f);

            // Mid deflection yields softer center response than linear (< 0.5)
            Vector2 half = CoreMovementController.ShapeInput(new Vector2(0.5f, 0f), 0.07f, 1.35f);
            Assert.Greater(half.x, 0f);
            Assert.Less(half.x, 0.5f);
        }

        [Test]
        public void CoreMovementController_LaunchRampStartsGentleAndReachesFullSpeed()
        {
            Assert.AreEqual(0.6f, CoreMovementController.EvaluateLaunchFactor(0f, 0.6f, 1.6f), 0.001f);

            float mid = CoreMovementController.EvaluateLaunchFactor(0.8f, 0.6f, 1.6f);
            Assert.AreEqual(0.8f, mid, 0.001f);

            Assert.AreEqual(1f, CoreMovementController.EvaluateLaunchFactor(1.6f, 0.6f, 1.6f), 0.001f);
            Assert.AreEqual(1f, CoreMovementController.EvaluateLaunchFactor(5f, 0.6f, 1.6f), 0.001f);
        }
    }
}
