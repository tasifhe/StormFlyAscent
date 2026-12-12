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

        [Test]
        public void ObstacleManager_NearMissAndHazardSmashAwardScoreAndCharge()
        {
            ObstacleManager manager = Track(new GameObject("ObstacleManager")).AddComponent<ObstacleManager>();
            int scoreBefore = manager.GetStats().score;
            float chargeBefore = manager.StormCharge;

            manager.RegisterNearMiss(25);
            Assert.AreEqual(1, manager.SessionNearMisses);
            Assert.AreEqual(scoreBefore + 25, manager.GetStats().score);
            Assert.Greater(manager.StormCharge, chargeBefore);

            manager.RegisterHazardSmash(30);
            Assert.AreEqual(1, manager.SessionHazardsSmashed);
            Assert.AreEqual(scoreBefore + 55, manager.GetStats().score);
        }

        [Test]
        public void MissionManager_TracksProgressAwardsCoinsAndReplacesCompletedSlot()
        {
            MissionManager.ClearSavedMissions();
            try
            {
                MissionManager missions = Track(new GameObject("MissionManager")).AddComponent<MissionManager>();
                missions.InitializeIfNeeded();

                Assert.AreEqual(MissionManager.SlotCount, missions.ActiveMissions.Length);
                MissionSlot slot0 = missions.ActiveMissions[0];
                Assert.IsNotNull(slot0);
                Assert.IsFalse(slot0.completed);

                int completedEvents = 0;
                missions.OnMissionCompleted += _ => completedEvents++;

                int coinsBefore = CustomizationManager.GetTotalCoins();
                if (slot0.type == MissionType.ReachScore)
                    missions.SetMissionProgressMax(MissionType.ReachScore, slot0.target);
                else
                    missions.AdvanceMissions(slot0.type, slot0.target);

                Assert.IsTrue(slot0.completed);
                Assert.IsTrue(slot0.completedThisRun);
                Assert.GreaterOrEqual(completedEvents, 1);
                Assert.GreaterOrEqual(CustomizationManager.GetTotalCoins(), coinsBefore + slot0.coinReward);

                missions.PrepareMissionsForNewRun();
                MissionSlot replaced = missions.ActiveMissions[0];
                Assert.IsNotNull(replaced);
                Assert.IsFalse(replaced.completed);
                Assert.AreEqual(0, replaced.progress);
            }
            finally
            {
                MissionManager.ClearSavedMissions();
            }
        }

        [Test]
        public void ObstacleSpawnerSimple_AllSevenFlightPatternsEvaluateCleanlyWithinBounds()
        {
            Vector2 lateral = new Vector2(-3.5f, 3.5f);
            Vector2 vertical = new Vector2(-0.5f, 5.5f);

            foreach (ObstacleSpawnerSimple.FlightPattern pattern in
                System.Enum.GetValues(typeof(ObstacleSpawnerSimple.FlightPattern)))
            {
                Vector2 prev = new Vector2(0f, 2.5f);
                for (int step = 0; step <= 4; step++)
                {
                    float t = step * 0.25f;
                    Vector2 raw = ObstacleSpawnerSimple.EvaluatePatternOffset(pattern, t, lateral, vertical);
                    Assert.IsFalse(float.IsNaN(raw.x) || float.IsNaN(raw.y), $"NaN for {pattern} at t={t}");

                    Vector2 clamped = ObstacleSpawnerSimple.ClampReachableOffset(
                        prev, raw, lateral, vertical, 3.8f, 2.6f);
                    Assert.GreaterOrEqual(clamped.x, lateral.x);
                    Assert.LessOrEqual(clamped.x, lateral.y);
                    Assert.GreaterOrEqual(clamped.y, vertical.x);
                    Assert.LessOrEqual(clamped.y, vertical.y);
                    prev = clamped;
                }
            }
        }

        [Test]
        public void ObjectPool_RestoresPrefabScaleAcrossReuse()
        {
            ObjectPool pool = Track(new GameObject("ScalePool")).AddComponent<ObjectPool>();
            GameObject prefab = Track(new GameObject("ScaledVFX"));
            prefab.transform.localScale = new Vector3(2f, 2f, 2f);
            prefab.SetActive(false);

            GameObject first = Track(pool.Get(prefab));
            Assert.AreEqual(new Vector3(2f, 2f, 2f), first.transform.localScale);

            first.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
            pool.Return(first);

            GameObject second = Track(pool.Get(prefab));
            Assert.AreSame(first, second);
            Assert.AreEqual(new Vector3(2f, 2f, 2f), second.transform.localScale);
        }

        [Test]
        public void DynamicAtmosphereController_ZoneThresholdsPaceProgressionCleanly()
        {
            Assert.AreEqual(0, DynamicAtmosphereController.EvaluateZoneIndex(0));
            Assert.AreEqual(0, DynamicAtmosphereController.EvaluateZoneIndex(799));
            Assert.AreEqual(1, DynamicAtmosphereController.EvaluateZoneIndex(800));
            Assert.AreEqual(1, DynamicAtmosphereController.EvaluateZoneIndex(1999));
            Assert.AreEqual(2, DynamicAtmosphereController.EvaluateZoneIndex(2000));
            Assert.AreEqual(2, DynamicAtmosphereController.EvaluateZoneIndex(3999));
            Assert.AreEqual(3, DynamicAtmosphereController.EvaluateZoneIndex(4000));
        }

        [Test]
        public void RingObstacle_EvaluatePlaneCrossingDistinguishesPerfectCleanRimAndMiss()
        {
            const float inner = 4.49f;
            const float outer = 6.03f;
            const float birdR = 0.55f;
            const float perf = 0.50f;

            Assert.AreEqual(RingObstacle.CrossingResult.PassPerfect,
                RingObstacle.EvaluatePlaneCrossing(1.0f, inner, outer, birdR, perf));
            Assert.AreEqual(RingObstacle.CrossingResult.PassClean,
                RingObstacle.EvaluatePlaneCrossing(3.2f, inner, outer, birdR, perf));
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                RingObstacle.EvaluatePlaneCrossing(5.2f, inner, outer, birdR, perf));
            Assert.AreEqual(RingObstacle.CrossingResult.MissedOutside,
                RingObstacle.EvaluatePlaneCrossing(7.0f, inner, outer, birdR, perf));
        }

        [Test]
        public void RingObstacle_EvaluateEllipticalPlaneCrossingCatchesWingtipRimHits()
        {
            const float inner = 4.49f;
            const float outer = 6.03f;
            const float wingHalfW = 1.45f;
            const float bodyHalfH = 0.65f;
            const float perf = 0.50f;

            Assert.AreEqual(RingObstacle.CrossingResult.PassPerfect,
                RingObstacle.EvaluateEllipticalPlaneCrossing(0f, 0f, inner, outer, wingHalfW, bodyHalfH, perf));
            Assert.AreEqual(RingObstacle.CrossingResult.PassClean,
                RingObstacle.EvaluateEllipticalPlaneCrossing(2.5f, 0f, inner, outer, wingHalfW, bodyHalfH, perf));
            // 3.3 + 1.45 = 4.75 > 4.49 -> wingtip hits inside ring rim
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                RingObstacle.EvaluateEllipticalPlaneCrossing(3.3f, 0f, inner, outer, wingHalfW, bodyHalfH, perf));
            // Vertical offset uses smaller torso half-height: 3.6 + 0.65 = 4.25 <= 4.49 -> clean pass
            Assert.AreEqual(RingObstacle.CrossingResult.PassClean,
                RingObstacle.EvaluateEllipticalPlaneCrossing(0f, 3.6f, inner, outer, wingHalfW, bodyHalfH, perf));
            // 4.1 + 0.65 = 4.75 > 4.49 -> torso hits top/bottom rim
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                RingObstacle.EvaluateEllipticalPlaneCrossing(0f, 4.1f, inner, outer, wingHalfW, bodyHalfH, perf));
            // 7.2 - 1.45 = 5.75 <= 6.03 -> wing clips outside edge of ring
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                RingObstacle.EvaluateEllipticalPlaneCrossing(7.2f, 0f, inner, outer, wingHalfW, bodyHalfH, perf));
            // 7.6 - 1.45 = 6.15 > 6.03 -> cleanly outside
            Assert.AreEqual(RingObstacle.CrossingResult.MissedOutside,
                RingObstacle.EvaluateEllipticalPlaneCrossing(7.6f, 0f, inner, outer, wingHalfW, bodyHalfH, perf));
        }

        [Test]
        public void ObstacleManager_DamageGracePeriodBlocksImmediateDoubleHit()
        {
            Assert.IsTrue(ObstacleManager.IsInDamageGracePeriod(10.0f, 11.1f));
            Assert.IsFalse(ObstacleManager.IsInDamageGracePeriod(11.1f, 11.1f));
            Assert.IsFalse(ObstacleManager.IsInDamageGracePeriod(12.0f, 11.1f));
        }

        [Test]
        public void ObstacleManager_FailureRaisesInteractionEventAndCostsLife()
        {
            ObstacleManager manager = Track(new GameObject("ObstacleManager")).AddComponent<ObstacleManager>();
            RingObstacle ring = Track(new GameObject("Ring")).AddComponent<RingObstacle>();
            manager.maxFailures = 3;
            manager.useGameOverSystem = true;

            int failureEvents = 0;
            manager.OnObstacleInteraction += (obstacle, success) => { if (!success) failureEvents++; };

            int livesBefore = manager.RemainingLives;
            manager.OnObstaclePassed(ring, false);

            Assert.AreEqual(1, failureEvents, "A failure that costs a life must raise OnObstacleInteraction(false)");
            Assert.AreEqual(livesBefore - 1, manager.RemainingLives);
        }

        [Test]
        public void PlayerDetectionUtility_FlightBodyIsTheSteeringTransformNotTheRoot()
        {
            Transform root = Track(new GameObject("PlayerRoot")).transform;
            Transform body = Track(new GameObject("Player GFX")).transform;
            body.SetParent(root, false);
            body.localPosition = new Vector3(3f, 2f, 0f);

            PlayerDetectionUtility.RegisterPlayer(root, body);
            Assert.AreSame(body, PlayerDetectionUtility.GetFlightBody());
            Assert.AreSame(root, PlayerDetectionUtility.GetCachedPlayer());

            PlayerDetectionUtility.RegisterPlayer(root, null);
            Assert.AreSame(root, PlayerDetectionUtility.GetFlightBody(), "Falls back to the root when no body is given");

            PlayerDetectionUtility.ClearCache();
            Assert.IsNull(PlayerDetectionUtility.GetCachedPlayer());
        }

        [Test]
        public void CoreMovementController_RegistersSteeringBodyAsFlightBody()
        {
            GameObject root = Track(new GameObject("Player"));
            Transform gfx = new GameObject("Player GFX").transform;
            gfx.SetParent(root.transform, false);

            root.SetActive(false);
            CoreMovementController movement = root.AddComponent<CoreMovementController>();
            var so = new UnityEditor.SerializedObject(movement);
            so.FindProperty("playerTransform").objectReferenceValue = gfx;
            so.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreSame(gfx, movement.FlightBody);
        }

        private static float BruteForceMaxReach(Vector2 c, Vector2 a, Vector2 b)
        {
            float max = 0f;
            for (int i = 0; i < 20000; i++)
            {
                float t = i * (2f * Mathf.PI / 20000f);
                max = Mathf.Max(max, (c + a * Mathf.Cos(t) + b * Mathf.Sin(t)).magnitude);
            }
            return max;
        }

        [Test]
        public void FlightHitGeometry_ProjectedReachMatchesTheTrueOutline()
        {
            // Axis-aligned: reach along x is centre +/- the wing half-width.
            FlightHitGeometry.ProjectedReach(new Vector2(3f, 0f), new Vector2(1.45f, 0f), new Vector2(0f, 0.65f), Vector2.zero,
                out float min, out float max);
            Assert.AreEqual(4.45f, max, 0.01f);
            Assert.AreEqual(1.55f, min, 0.01f);

            // Off-centre on a diagonal: the farthest wingtip is not on the radial line, which the old
            // "centre + extent along the radius" shortcut missed. Compare against a dense brute force.
            Vector2 c = new Vector2(2.5f, 2.5f), wing = new Vector2(2f, 0f), body = new Vector2(0f, 0.65f);
            FlightHitGeometry.ProjectedReach(c, wing, body, Vector2.zero, out _, out float exactMax);
            float truth = BruteForceMaxReach(c, wing, body);
            Assert.AreEqual(truth, exactMax, 0.01f);

            float ux = c.x / c.magnitude, uy = c.y / c.magnitude;
            float oldShortcut = c.magnitude + Mathf.Sqrt(ux * ux * 4f + uy * uy * 0.65f * 0.65f);
            Assert.Greater(truth - oldShortcut, 0.05f, "The old shortcut under-reported the wingtip reach");

            // Origin inside the outline -> nearest distance is zero.
            FlightHitGeometry.ProjectedReach(new Vector2(0.5f, 0f), new Vector2(1.45f, 0f), new Vector2(0f, 0.65f), Vector2.zero,
                out float insideMin, out _);
            Assert.AreEqual(0f, insideMin, 0.0001f);
        }

        [Test]
        public void FlightHitGeometry_BankedWingsClipRimThatLevelWingsClear()
        {
            const float inner = 4.49f, outer = 6.03f, perfect = 0.5f;
            Vector2 above = new Vector2(0f, 3f);

            // Level bird 3 units above centre: the short body axis points at the rim -> clean pass.
            Assert.AreEqual(RingObstacle.CrossingResult.PassClean,
                FlightHitGeometry.ClassifyRingCrossing(above, new Vector2(2f, 0f), new Vector2(0f, 0.65f), Vector2.zero, inner, outer, perfect));

            // Same spot, banked 90 degrees: a wingtip now points at the rim -> rim hit.
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                FlightHitGeometry.ClassifyRingCrossing(above, new Vector2(0f, 2f), new Vector2(-0.65f, 0f), Vector2.zero, inner, outer, perfect));
        }

        [Test]
        public void FlightHitGeometry_YawShortensTheWingsAndPitchShowsTheBodyLength()
        {
            const float inner = 4.49f, outer = 6.03f, perfect = 0.5f;
            Vector2 side = new Vector2(3.3f, 0f);

            // Flying square-on, 3.3 + 2 > 4.49 -> the wingtip clips.
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                FlightHitGeometry.ClassifyRingCrossing(side, new Vector2(2f, 0f), new Vector2(0f, 0.4f), Vector2.zero, inner, outer, perfect));

            // Yawed 60 degrees through the ring: the wings project to half length, 3.3 + 1 < 4.49 -> clean.
            float yawCos = Mathf.Cos(60f * Mathf.Deg2Rad);
            Assert.AreEqual(RingObstacle.CrossingResult.PassClean,
                FlightHitGeometry.ClassifyRingCrossing(side, new Vector2(2f * yawCos, 0f), new Vector2(0f, 0.4f), Vector2.zero, inner, outer, perfect));

            // Diving steeply near the top of the hole: the body's length now spans vertically and clips.
            Vector2 high = new Vector2(0f, 3.9f);
            Assert.AreEqual(RingObstacle.CrossingResult.PassClean,
                FlightHitGeometry.ClassifyRingCrossing(high, new Vector2(1.45f, 0f), new Vector2(0f, 0.33f), Vector2.zero, inner, outer, perfect));
            float pitchSin = Mathf.Sin(50f * Mathf.Deg2Rad);
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                FlightHitGeometry.ClassifyRingCrossing(high, new Vector2(1.45f, 0f), new Vector2(0f, 0.33f), new Vector2(0f, 0.9f * pitchSin), inner, outer, perfect));
        }

        [Test]
        public void FlightHitGeometry_SpireSweepCatchesWingtipsAndFastFlight()
        {
            Vector3 wing = new Vector3(1.45f, 0f, 0f), height = new Vector3(0f, 0.33f, 0f), length = new Vector3(0f, 0f, 0.7f);
            Vector3 spire = Vector3.zero;
            const float radius = 0.88f, halfHeight = 1.9f;

            // Body passes 1.8 to the side: only the wingtip (0.88 + 1.45 = 2.33) reaches the spire -> hit.
            Assert.IsTrue(FlightHitGeometry.SweptEllipsoidHitsCylinder(
                new Vector3(1.8f, 0f, -1f), new Vector3(1.8f, 0f, 1f), wing, height, length, spire, Vector3.up, radius, halfHeight));

            // 2.6 to the side clears it.
            Assert.IsFalse(FlightHitGeometry.SweptEllipsoidHitsCylinder(
                new Vector3(2.6f, 0f, -1f), new Vector3(2.6f, 0f, 1f), wing, height, length, spire, Vector3.up, radius, halfHeight));

            // A single huge step straight through the spire (low frame rate) still registers.
            Assert.IsTrue(FlightHitGeometry.SweptEllipsoidHitsCylinder(
                new Vector3(0f, 0f, -12f), new Vector3(0f, 0f, 12f), wing, height, length, spire, Vector3.up, radius, halfHeight));

            // Flying over the top of the spire clears it.
            Assert.IsFalse(FlightHitGeometry.SweptEllipsoidHitsCylinder(
                new Vector3(0f, 2.6f, -1f), new Vector3(0f, 2.6f, 1f), wing, height, length, spire, Vector3.up, radius, halfHeight));
        }

        [Test]
        public void FlightHitGeometry_CoinSweepCollectsAlongTheWholeFramePath()
        {
            Vector3 coin = new Vector3(0f, 0f, 5f);
            Assert.AreEqual(0f, FlightHitGeometry.DistanceToSegment(coin, Vector3.zero, new Vector3(0f, 0f, 10f)), 0.0001f);
            Assert.AreEqual(5f, FlightHitGeometry.DistanceToSegment(coin, Vector3.zero, Vector3.zero), 0.0001f);
            Assert.AreEqual(1f, FlightHitGeometry.DistanceToSegment(new Vector3(1f, 0f, 5f), Vector3.zero, new Vector3(0f, 0f, 10f)), 0.0001f);
        }

        [Test]
        public void FlightHitbox_FitShapeAppliesForgivenessAndClamps()
        {
            Vector3 forgive = new Vector3(0.72f, 0.85f, 0.8f);
            Vector3 min = new Vector3(0.6f, 0.2f, 0.3f), max = new Vector3(2.4f, 0.9f, 1.4f);

            Vector3 pigeon = FlightHitbox.FitShape(2.07f, 0.39f, 0.89f, forgive, min, max);
            Assert.AreEqual(2.07f * 0.72f, pigeon.x, 0.001f);
            Assert.AreEqual(0.39f * 0.85f, pigeon.y, 0.001f);
            Assert.AreEqual(0.89f * 0.8f, pigeon.z, 0.001f);

            Vector3 extreme = FlightHitbox.FitShape(9f, 0.01f, 5f, forgive, min, max);
            Assert.AreEqual(max.x, extreme.x, 0.001f);
            Assert.AreEqual(min.y, extreme.y, 0.001f);
            Assert.AreEqual(max.z, extreme.z, 0.001f);
        }

        [Test]
        public void RingObstacle_EvaluateCrossingUsesTheHitboxNotThePivot()
        {
            RingObstacle ring = Track(new GameObject("Ring")).AddComponent<RingObstacle>();
            ring.ConfigureRingType(RingObstacle.RingType.Standard, 1f);

            GameObject body = Track(new GameObject("Player GFX"));
            FlightHitbox hitbox = body.AddComponent<FlightHitbox>();
            hitbox.SetShape(new Vector3(0f, -0.34f, 0f), new Vector3(1.45f, 0.33f, 0.7f));

            // Bird pivot 3.5 below the ring centre; the visible bird (hitbox) sits a further 0.34 down.
            // 3.84 + 0.33 = 4.17 < 4.49 -> clean. Measured at the pivot +0.38 (the old test point) it
            // would have looked like 3.12 from centre, far from the rim it actually comes close to.
            body.transform.position = new Vector3(0f, -3.5f, 0f);
            Vector3 local = ring.transform.InverseTransformPoint(hitbox.WorldCenter);
            Assert.AreEqual(-3.84f, local.y, 0.001f);
            Assert.AreEqual(RingObstacle.CrossingResult.PassClean,
                ring.EvaluateCrossing(hitbox, local + Vector3.back, local + Vector3.forward));

            // Banking hard at the same spot swings a wing toward the rim -> rim hit.
            body.transform.rotation = Quaternion.Euler(0f, 0f, 80f);
            local = ring.transform.InverseTransformPoint(hitbox.WorldCenter);
            Assert.AreEqual(RingObstacle.CrossingResult.HitBorder,
                ring.EvaluateCrossing(hitbox, local + Vector3.back, local + Vector3.forward));
        }

        [Test]
        public void GameplayContext_InjectsEveryObstacleAndCoinUnderARoot()
        {
            GameObject root = Track(new GameObject("Segment"));
            RingObstacle ring = new GameObject("Ring").AddComponent<RingObstacle>();
            ring.transform.SetParent(root.transform, false);
            HazardObstacle hazard = new GameObject("Spire").AddComponent<HazardObstacle>();
            hazard.transform.SetParent(root.transform, false);
            hazard.gameObject.SetActive(false);

            Assert.IsFalse(ring.IsInjected);
            var context = new GameplayContext(null, null, null, null);
            context.InjectInto(root);

            Assert.IsTrue(ring.IsInjected);
            Assert.IsTrue(hazard.IsInjected, "Inactive obstacles are injected too");
        }

        [Test]
        public void FlightPacingDirector_RampsSmoothlyAndKeepsWarmupGentle()
        {
            var director = new FlightPacingDirector();
            director.SetSeed(7);

            SegmentPlan first = director.PlanSegment(1);
            Assert.AreEqual(0f, first.difficulty, 0.0001f, "Warm-up segments stay at zero difficulty");
            Assert.AreEqual(ObstacleSpawnerSimple.FlightPattern.GentleArc, first.pattern);
            Assert.AreEqual(0f, first.hazardChance);
            Assert.AreEqual(0f, first.movingChance);

            float prev = -1f;
            for (int seg = 0; seg < 40; seg++)
            {
                float d = FlightPacingDirector.BaseDifficulty(seg, director.warmupSegments, director.rampSegments);
                Assert.GreaterOrEqual(d, prev, "Base difficulty never drops");
                Assert.LessOrEqual(d, 1f);
                prev = d;
            }
            Assert.Greater(prev, 0.9f, "Late game approaches full difficulty");

            SegmentPlan late = director.PlanSegment(30);
            Assert.Less(late.ringScale, first.ringScale, "Rings shrink as difficulty rises");
            Assert.Greater(late.minStepDistance, first.minStepDistance, "Rings spread further apart");
        }

        [Test]
        public void FlightPacingDirector_InsertsBreathersBetweenIntensityWaves()
        {
            var director = new FlightPacingDirector { warmupSegments = 2, breatherEvery = 5 };
            director.SetSeed(3);

            int breathers = 0;
            for (int seg = 0; seg <= 22; seg++)
            {
                SegmentPlan plan = director.PlanSegment(seg);
                if (!plan.isBreather) continue;
                breathers++;
                Assert.AreEqual(0f, plan.hazardChance, "Breathers have no hazards");
                Assert.AreEqual(0f, plan.movingChance, "Breathers have only static rings");
                Assert.AreEqual(director.ringScaleRange.x, plan.ringScale, 0.0001f, "Breathers use the largest rings");
            }
            Assert.AreEqual(4, breathers, "Segments 7, 12, 17 and 22 are breathers");
        }

        [Test]
        public void FlightPacingDirector_AdaptsToPlayerPerformance()
        {
            var struggling = new FlightPacingDirector();
            var cruising = new FlightPacingDirector();
            struggling.SetSeed(1);
            cruising.SetSeed(1);

            for (int i = 0; i < 10; i++)
            {
                struggling.RecordResult(i % 2 == 0); // 50% success
                cruising.RecordResult(true);         // 100% success
            }

            Assert.Less(struggling.PerformanceScore, 0f);
            Assert.Greater(cruising.PerformanceScore, 0f);

            const int seg = 9; // not a breather
            Assert.IsFalse(struggling.IsBreather(seg));
            Assert.Less(struggling.PlanSegment(seg).difficulty, cruising.PlanSegment(seg).difficulty);
        }

        [Test]
        public void FlightPacingDirector_PatternBagNeverRepeatsBackToBack()
        {
            var director = new FlightPacingDirector();
            director.SetSeed(11);

            ObstacleSpawnerSimple.FlightPattern? last = null;
            for (int seg = 3; seg < 80; seg++)
            {
                SegmentPlan plan = director.PlanSegment(seg);
                if (plan.isBreather) { last = null; continue; }
                if (last.HasValue)
                    Assert.AreNotEqual(last.Value, plan.pattern, $"Pattern repeated at segment {seg}");
                last = plan.pattern;
            }
        }

        [Test]
        public void ObstacleManager_WarmupForgivesOnlyEarlyFailures()
        {
            Assert.IsTrue(ObstacleManager.ShouldForgiveWarmupFailure(1, 0, 4, 2));
            Assert.IsTrue(ObstacleManager.ShouldForgiveWarmupFailure(4, 1, 4, 2));
            Assert.IsFalse(ObstacleManager.ShouldForgiveWarmupFailure(3, 2, 4, 2), "Forgiveness budget used up");
            Assert.IsFalse(ObstacleManager.ShouldForgiveWarmupFailure(5, 0, 4, 2), "Past the warm-up obstacles");
            Assert.IsFalse(ObstacleManager.ShouldForgiveWarmupFailure(1, 0, 4, 0), "Disabled when budget is zero");
        }

        [Test]
        public void VolumeIconSwitcher_TreatsZeroAsMuted()
        {
            Assert.IsTrue(VolumeIconSwitcher.IsMuted(0f, 0.001f));
            Assert.IsFalse(VolumeIconSwitcher.IsMuted(0.85f, 0.001f));
        }

        [Test]
        public void CustomizationManager_LegacyStormEagleOwnersKeepTheirBird()
        {
            const string eagle = CustomizationManager.LegacyStarterSkinName;

            Assert.IsTrue(CustomizationManager.ShouldGrantLegacyStarter(false, false, eagle, true), "Old save with Storm Eagle equipped");
            Assert.IsTrue(CustomizationManager.ShouldGrantLegacyStarter(false, false, "", true), "Old save that played but never stored a skin");

            Assert.IsFalse(CustomizationManager.ShouldGrantLegacyStarter(false, false, "", false), "Fresh install");
            Assert.IsFalse(CustomizationManager.ShouldGrantLegacyStarter(false, false, "Sky Pigeon", true), "Current-version save");
            Assert.IsFalse(CustomizationManager.ShouldGrantLegacyStarter(true, false, eagle, true), "Already migrated");
            Assert.IsFalse(CustomizationManager.ShouldGrantLegacyStarter(false, true, eagle, true), "Already unlocked");
        }

        [Test]
        public void BirdTrailController_FindsWingtipAndTailBonesOnAllCatalogBirds()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BirdCatalog>("Assets/Data/Birds/BirdCatalog.asset");
            Assert.IsNotNull(catalog, "BirdCatalog.asset missing");
            Assert.GreaterOrEqual(catalog.birds.Count, 11);

            foreach (BirdSkin bird in catalog.birds)
            {
                Assert.IsNotNull(bird.birdPrefab, $"Missing birdPrefab on {bird.skinName}");
                bool found = BirdTrailController.TryFindBirdTrailAnchors(
                    bird.birdPrefab.transform,
                    out Transform leftWing,
                    out Transform rightWing,
                    out Transform tailAnchor);

                Assert.IsTrue(found, $"Failed to locate wing anchors on {bird.skinName}");
                Assert.IsNotNull(leftWing, $"Missing left wingtip on {bird.skinName}");
                Assert.IsNotNull(rightWing, $"Missing right wingtip on {bird.skinName}");
                Assert.IsNotNull(tailAnchor, $"Missing tail anchor on {bird.skinName}");
            }
        }

        [Test]
        public void ObstacleSpawnerSimple_SplitChoiceRingsHaveClearDaylightSeparation()
        {
            const float splitScale = 0.68f;
            const float outerRadius = 6.03f * splitScale;
            const float zStagger = 6.5f;

            ObstacleSpawnerSimple.ComputeSplitGateOffsets(
                4.4f, 0.2f, 5.0f, false,
                out Vector2 safeOffset, out Vector2 riskOffset);

            Vector3 safePos = new Vector3(safeOffset.x, safeOffset.y, -zStagger * 0.5f);
            Vector3 riskPos = new Vector3(riskOffset.x, riskOffset.y, zStagger * 0.5f);

            Assert.IsTrue(ObstacleSpawnerSimple.AreRingsSeparated(
                safePos, outerRadius,
                riskPos, outerRadius, 2.0f));
        }

        [Test]
        public void DynamicJoystick_OnPointerDownOnStretchedCanvasStartsNeutralZero()
        {
            GameObject canvasGo = Track(new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas)));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(1080f, 1920f);
            canvasRt.position = new Vector3(540f, 960f, 0f);

            GameObject joyGo = Track(new GameObject("DynamicJoystick", typeof(RectTransform), typeof(DynamicJoystick)));
            joyGo.transform.SetParent(canvasRt, false);
            RectTransform joyRt = joyGo.GetComponent<RectTransform>();
            joyRt.anchorMin = Vector2.zero;
            joyRt.anchorMax = Vector2.one;
            joyRt.sizeDelta = Vector2.zero;
            joyRt.anchoredPosition = Vector2.zero;

            GameObject bgGo = Track(new GameObject("Background", typeof(RectTransform)));
            bgGo.transform.SetParent(joyRt, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0.5f, 0.5f);
            bgRt.anchorMax = new Vector2(0.5f, 0.5f);
            bgRt.pivot = new Vector2(0.5f, 0.5f);
            bgRt.sizeDelta = new Vector2(256f, 256f);

            GameObject handleGo = Track(new GameObject("Handle", typeof(RectTransform)));
            handleGo.transform.SetParent(bgRt, false);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(128f, 128f);

            DynamicJoystick joy = joyGo.GetComponent<DynamicJoystick>();
            var so = new UnityEditor.SerializedObject(joy);
            so.FindProperty("background").objectReferenceValue = bgRt;
            so.FindProperty("handle").objectReferenceValue = handleRt;
            so.ApplyModifiedPropertiesWithoutUndo();

            Canvas.ForceUpdateCanvases();

            var downEvent = new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = new Vector2(540f, 400f)
            };
            joy.OnPointerDown(downEvent);

            Assert.AreEqual(0f, joy.Horizontal, 0.001f);
            Assert.AreEqual(0f, joy.Vertical, 0.001f);

            // Dragging upward after initial touch must produce positive vertical input
            var dragUpEvent = new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = new Vector2(540f, 500f)
            };
            joy.OnDrag(dragUpEvent);
            Assert.Greater(joy.Vertical, 0.5f);

            joy.OnPointerUp(dragUpEvent);
            Assert.AreEqual(0f, joy.Horizontal, 0.001f);
            Assert.AreEqual(0f, joy.Vertical, 0.001f);
        }

        [Test]
        public void BirdTrailController_ShiftParticlesTranslatesByNegativeDelta()
        {
            var particles = new ParticleSystem.Particle[3];
            particles[0].position = new Vector3(10f, 5f, 1000f);
            particles[1].position = new Vector3(-2f, 1.5f, 995f);
            particles[2].position = new Vector3(0f, 0f, 999f);

            Vector3 delta = new Vector3(0f, 0f, 1000f);
            BirdTrailController.ShiftParticles(particles, 2, delta);

            Assert.AreEqual(new Vector3(10f, 5f, 0f), particles[0].position);
            Assert.AreEqual(new Vector3(-2f, 1.5f, -5f), particles[1].position);
            // Count = 2 stops before index 2
            Assert.AreEqual(new Vector3(0f, 0f, 999f), particles[2].position);
        }

        [Test]
        public void ObstacleSpawnerSimple_EnforceMinimumStepPreventsAdjacentIdenticalRings()
        {
            Vector2 lateralRange = new Vector2(-4.6f, 4.6f);
            Vector2 verticalRange = new Vector2(-1.2f, 6.2f);
            const float minStep = 4.2f;

            Vector2 prev = new Vector2(0f, 2.5f);
            for (int i = 0; i < 40; i++)
            {
                Vector2 next = ObstacleSpawnerSimple.EnforceMinimumStep(
                    prev, prev, lateralRange, verticalRange, minStep, 6.2f, 4.6f);

                Assert.GreaterOrEqual(Vector2.Distance(prev, next), minStep - 0.01f);
                Assert.GreaterOrEqual(next.x, lateralRange.x);
                Assert.LessOrEqual(next.x, lateralRange.y);
                Assert.GreaterOrEqual(next.y, verticalRange.x);
                Assert.LessOrEqual(next.y, verticalRange.y);
                prev = next;
            }
        }

        [Test]
        public void ObstacleSpawnerSimple_StationaryBirdFailsMajorityOfGeneratedRings()
        {
            Vector2 lateralRange = new Vector2(-4.6f, 4.6f);
            Vector2 verticalRange = new Vector2(-1.2f, 6.2f);
            const float ringScale = 0.72f;
            float innerRadius = 4.49f * ringScale;
            float outerRadius = 6.03f * ringScale;
            const float wingHalfW = 1.45f;
            const float bodyHalfH = 0.65f;

            Vector2 idleBird = new Vector2(0f, 1.5f);
            Vector2 prev = new Vector2(-3.2f, 3.8f);
            int passes = 0;
            const int totalRings = 200;

            for (int i = 0; i < totalRings; i++)
            {
                var pattern = (ObstacleSpawnerSimple.FlightPattern)(i % 7);
                float t = (i % 5) / 4f;
                Vector2 raw = ObstacleSpawnerSimple.EvaluatePatternOffset(pattern, t, lateralRange, verticalRange);
                Vector2 clamped = ObstacleSpawnerSimple.ClampReachableOffset(prev, raw, lateralRange, verticalRange, 6.2f, 4.6f);
                Vector2 finalOffset = ObstacleSpawnerSimple.EnforceMinimumStep(
                    prev, clamped, lateralRange, verticalRange, 4.2f, 6.2f, 4.6f);
                prev = finalOffset;

                var result = RingObstacle.EvaluateEllipticalPlaneCrossing(
                    idleBird.x - finalOffset.x,
                    idleBird.y - finalOffset.y,
                    innerRadius,
                    outerRadius,
                    wingHalfW,
                    bodyHalfH,
                    0.5f);

                if (result == RingObstacle.CrossingResult.PassPerfect ||
                    result == RingObstacle.CrossingResult.PassClean)
                {
                    passes++;
                }
            }

            float passRate = (float)passes / totalRings;
            Assert.LessOrEqual(passRate, 0.30f, $"Stationary bird pass rate was {passRate:P1}");
        }

        [Test]
        public void BirdCatalog_UnlockHierarchyStartsAtPigeonWithValidSequentialChain()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BirdCatalog>("Assets/Data/Birds/BirdCatalog.asset");
            Assert.IsNotNull(catalog, "BirdCatalog.asset missing");
            Assert.AreEqual(11, catalog.birds.Count);

            BirdSkin starter = catalog.birds[0];
            Assert.AreEqual("Sky Pigeon", starter.skinName);
            Assert.IsTrue(starter.IsStarter);
            Assert.AreEqual(0, starter.cost);
            Assert.IsTrue(starter.isUnlocked);

            Assert.AreEqual("Storm Eagle", catalog.birds[catalog.birds.Count - 1].skinName);

            var seen = new HashSet<string> { starter.skinName };
            int prevCost = starter.cost;
            int prevScore = starter.requiredBestScore;

            for (int i = 1; i < catalog.birds.Count; i++)
            {
                BirdSkin bird = catalog.birds[i];
                Assert.IsFalse(bird.IsStarter, $"{bird.skinName} should not be a free starter");
                Assert.IsFalse(bird.isUnlocked, $"{bird.skinName} should start locked");
                Assert.IsTrue(seen.Contains(bird.requiresSkinName),
                    $"{bird.skinName} prerequisite '{bird.requiresSkinName}' must appear earlier in catalog");
                Assert.GreaterOrEqual(bird.cost, prevCost);
                Assert.GreaterOrEqual(bird.requiredBestScore, prevScore);

                prevCost = bird.cost;
                prevScore = bird.requiredBestScore;
                seen.Add(bird.skinName);
            }
        }

        [Test]
        public void BirdCatalog_GetUnlockStatus_EnforcesPrereqScoreAndCoins()
        {
            var starter = new BirdSkin
            {
                skinName = "Sky Pigeon",
                cost = 0,
                requiresSkinName = "",
                requiredBestScore = 0
            };
            var tier1 = new BirdSkin
            {
                skinName = "Spark Sparrow",
                cost = 40,
                requiresSkinName = "Sky Pigeon",
                requiredBestScore = 250
            };
            var tier2 = new BirdSkin
            {
                skinName = "Sky Bluebird",
                cost = 70,
                requiresSkinName = "Spark Sparrow",
                requiredBestScore = 500
            };

            bool NoneExtraUnlocked(string name) => name == "Sky Pigeon";
            bool SparrowUnlocked(string name) => name == "Sky Pigeon" || name == "Spark Sparrow";

            Assert.AreEqual(BirdUnlockStatus.Unlocked,
                BirdCatalog.GetUnlockStatus(starter, NoneExtraUnlocked, 0, 0, out _));

            Assert.AreEqual(BirdUnlockStatus.NeedsPrerequisite,
                BirdCatalog.GetUnlockStatus(tier2, NoneExtraUnlocked, 9999, 9999, out _));

            Assert.AreEqual(BirdUnlockStatus.NeedsScore,
                BirdCatalog.GetUnlockStatus(tier1, NoneExtraUnlocked, 100, 9999, out _));

            Assert.AreEqual(BirdUnlockStatus.NeedsCoins,
                BirdCatalog.GetUnlockStatus(tier1, NoneExtraUnlocked, 300, 20, out _));

            Assert.AreEqual(BirdUnlockStatus.Purchasable,
                BirdCatalog.GetUnlockStatus(tier1, NoneExtraUnlocked, 300, 40, out _));

            Assert.AreEqual(BirdUnlockStatus.Unlocked,
                BirdCatalog.GetUnlockStatus(tier1, SparrowUnlocked, 0, 0, out _));
        }
    }
}
