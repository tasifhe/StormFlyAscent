# StormFly Ascent — Session Handover

## 1. Project & Environment Overview
- **Project Path:** `E:\UnityProjects\StormFlyAscent`
- **Engine / Pipeline:** Unity `6000.3.30f1`, URP `17.3.0`, New Input System, DOTween, Animancer, Dreamteck Forever (endless spline level generation)
- **Target Platform:** Android (`IL2CPP` / `ARM64`), Portrait `1080×1920`
- **Git Branch:** `THE`
- **Last Commit:** `a7f9f3cc` (`Overhaul level generation, hit detection, joystick control, low-poly water, and mobile optimization`)
- **Working Tree:** Contains substantial **uncommitted** work since `a7f9f3cc` (details in Section 3 & 4). Do **not** commit/push unless explicitly asked.
- **Unity Tooling Notes:**
  - `com.coplaydev.unity-mcp` and Unity Pipeline (`com.unity.pipeline`) are installed.
  - When multiple Unity Editors are open (e.g., `Parcel Jam` on `7801`), target this project explicitly via `unity command --project-path "E:\UnityProjects\StormFlyAscent" ...` or `--port 7800`.
  - Never run headless `-batchmode` while the Unity Editor is open on this project.
  - Always preserve `.meta` files when moving/renaming files under `Assets/`.
  - Ignore the benign Editor console exception `CommandInvokationFailure: Unity Remote requirements check failed (adb.exe: no devices/emulators found)` when checking console errors on Android target.

---

## 2. Milestones Already Committed (Up Through `a7f9f3cc`)
- **Core Fixes & Input (`78305434`):** Fixed `UnityEngine.UI` compile errors, migrated to New Input System, fixed audio/gameplay bugs, added EditMode NUnit test suite (`Assets/Editor/Tests/CoreGameplayTests.cs`).
- **Main Menu & Branding (`091635bc`, `5fa0aacf`):** Rebuilt title screen, safe-area layout, async `LoadingScreenManager`, smooth transitions, custom hybrid-casual logo/icon/background, and multi-bird skin menu (`CustomizationManager`).
- **Gameplay Overhaul (`100458da`):** Added Storm Surge (`2x` score), 7 passive bird perks (`BirdPerkType`), color/special rings, coin arcs, pentatonic pass SFX, `DynamicAtmosphereController`, `MissionManager`, and tuned `CoreMovementController` (launch ramp + deadzone/curve shaping).
- **Level Gen, Controls, Water & Mobile Polish (`a7f9f3cc`):** Overhauled `ObstacleSpawnerSimple` (7 flight patterns, split choice gates, scenic clouds/crystals, milestone arches), fixed `DynamicJoystick` upward jump on touch, replaced water shader with stylized low-poly water, improved ring crossing math, and optimized mobile performance.

---

## 3. Uncommitted Work Completed Since `a7f9f3cc`

### A. Dynamic Audio & Soundscape
- Added `Assets/_Scripts/Core/DynamicSoundscapeController.cs` and `AudioManager.SetMusicIntensity(...)` in `Assets/_Scripts/Core/AudioManager.cs`.
- Wired SFX clips on `CrystalHazard.prefab`, `ObstacleManager`, and `MissionManager`, plus looping ambient audio.

### B. Bird Roster Expansion (11 Playable Birds) & Pigeon-First Unlock Hierarchy
- **Reworked Storm Eagle texture** to a natural hybrid-casual look: `Assets/Art/Materials/StormEagle_Stylized_Mat.mat` + stylized albedo texture & prefab.
- **Imported 6 animated low-poly FBX birds** (`Bird_4`, `Bird_8`, `Owl_2`, `Owl_3`, `Toucan`, `Volture`) using custom URP vertex-color shader `Assets/Art/Shaders/StormFly_VertexColorBird.shader`, built prefabs under `Assets/Prefabs/Birds/`, and generated 4 matching UI portraits (`Assets/UI/Birds/Bird_Bluebird.png`, `Bird_Toucan.png`, `Bird_Vulture.png`, `Bird_SnowOwl.png`).
- **Sequential Unlock Hierarchy** in `Assets/_Scripts/Core/BirdCatalog.cs` and `Assets/Data/Birds/BirdCatalog.asset`:
  - Added `BirdFamily` (`Starter`, `Songbird`, `Coastal`, `Tropical`, `Nocturnal`, `Raptor`), `BirdUnlockStatus` (`Unlocked`, `NeedsPrerequisite`, `NeedsScore`, `NeedsCoins`, `Purchasable`), `unlockTier`, `requiresSkinName`, `requiredBestScore`, `IsStarter`, `GetFamilyDisplayName`, `GetUnlockStatus`, `GetStarterBird`, and progression-ordered `GetNextLockedBird`.
  - **Exact 11-bird progression chain:**
    | # | Bird | Family | Tier | Cost | Req Score | Prerequisite | Perk |
    |---|---|---|---|---|---|---|---|
    | 0 | **Sky Pigeon** | Starter | 0 | 0 | 0 | *(none — starter)* | Wider PERFECT pass window |
    | 1 | **Spark Sparrow** | Songbird | 1 | 40 | 250 | Sky Pigeon | +35% faster Storm Surge charge |
    | 2 | **Sky Bluebird** | Songbird | 1 | 70 | 500 | Spark Sparrow | Long-range coin magnet |
    | 3 | **Gale Seagull** | Coastal | 2 | 110 | 850 | Sky Bluebird | Starts run with 1 Storm Shield |
    | 4 | **Cloud Duck** | Coastal | 2 | 150 | 1200 | Gale Seagull | +1 extra Heart (6 Hearts total) |
    | 5 | **Sun Toucan** | Tropical | 3 | 210 | 1700 | Cloud Duck | Long-range coin magnet |
    | 6 | **Shadow Crow** | Tropical | 3 | 270 | 2200 | Sun Toucan | +35% faster Storm Surge charge |
    | 7 | **Night Owl** | Nocturnal | 4 | 350 | 3000 | Shadow Crow | 2x score during Storm weather |
    | 8 | **Snowy Eagle Owl** | Nocturnal | 4 | 450 | 3800 | Night Owl | +25% Storm Surge duration |
    | 9 | **Canyon Vulture** | Raptor | 5 | 600 | 4800 | Snowy Eagle Owl | +1 extra Heart (6 Hearts total) |
    | 10 | **Storm Eagle** | Raptor | 5 | 900 | 6000 | Canyon Vulture | +25% Storm Surge duration |
- **Starter Enforcement & Progression UI:**
  - `Assets/_Scripts/UI/Menu/CustomizationManager.cs`: Only `skin.IsStarter` auto-unlocks; enforces prerequisite + `HighScore` + `PlayerCoins`; falls back to `Sky Pigeon` if saved `EquippedSkin` is locked; drives `TierBadgeText`, `UnlockRequirementText`, dynamic button sprites (`Yellow`/`Green`/`Gray`), and locked card dimming/tier labels.
  - `Assets/_Scripts/Player/Core Components/BirdVisualLoader.cs`: Falls back to `birdCatalog.GetStarterBird()` (`Sky Pigeon`) if the saved equipped skin is locked.
  - `Assets/_Scripts/UI/Gameplay/GameOverUI.cs`: `NextBirdProgressStrip` now reflects prerequisite, score-gate, coin progress, or ready-to-unlock state.

### C. UI Rework & Progress Bar Overhaul (Layer Lab `GUI Pro-CasualGame`)
- Created reusable 9-sliced progress bar component `Assets/_Scripts/UI/Common/UIProgressBar.cs` using `Slider_Basic02_Bg` (dark navy track) + inset `FillArea` (`RectMask2D`) + `Slider_Level01_Fill_Blue/Yellow/Green/White` (`Image.Type.Sliced`) so partial fills keep crisp rounded caps (eliminating the old tapered spike bars).
- **Main Menu (`Assets/Scenes/Main Menu.unity` & `Assets/Prefabs/UI/BirdSkinCard.prefab`):**
  - Rebuilt `Stat_SPEED`, `Stat_AGILITY`, `Stat_STABILITY` and `LoadingCanvas/Slider_LoadingBar` with Layer Lab bars.
  - Upgraded `ShowcaseFrame` (`Popup01_Single_Navy`), `SelectButton` (`Button01_175_Yellow/Green/Gray`), `BirdSkinCard` (`CardFrame04_Single_Blue_Bg_n` + hollow gold `BorderFrame_Round01_White2` `SelectedFrame`), and added `TierBadgeText` & `UnlockRequirementText`.
- **Level 1 (`Assets/Scenes/Levels/Level 1.unity` & `GameplayHUD.cs`):**
  - Upgraded `StormMeter` and Game Over `NextBirdProgressStrip/BarBg` to `UIProgressBar`.
  - Upgraded `ScoreCard`, `NextBirdProgressStrip`, and `MissionsCard` frames to `Popup01_Single_Navy`.

### D. Wingtip Trails & Origin-Reset Forward-Streak Fix
- Updated `Assets/_Scripts/Player/Core Components/BirdTrailController.cs`:
  - Bone-attached wingtip & tail trails (`TryFindBirdTrailAnchors` verified across all 11 catalog bird rigs) + soft glow motes (`BirdWindTrail_Mat.mat`, `BirdSparkMote_Mat.mat`).
  - Subscribed `HandleOriginOffset(Vector3 delta)` to `Dreamteck.Forever.OriginReset.onOriginOffset` to shift **all** world-space `ParticleSystem` children under the bird (`GetComponentsInChildren<ParticleSystem>(true)`) by `-delta`, clear trails, and pause `wingTrails`/`tailTrail`/`surgeTrails` for 2 frames before resuming.
  - Added `Time.unscaledDeltaTime > 0.1f` frame-hitch guard and `LateUpdate()` teleport guard (`sqrMagnitude > 100f`).

### E. Accurate Elliptical Hit Detection, Anti-AFK Ring Pacing & Cliff Variety
- **Hit Detection (`RingObstacle.cs`, `ObstacleManager.cs`, `HazardObstacle.cs`):**
  - Added elliptical plane-crossing check `RingObstacle.EvaluateEllipticalPlaneCrossing` (separating `wingHalfWidth = 1.45f` vs `bodyHalfHeight = 0.65f`) so wingtip rim clips register accurately.
  - Added `1.1s` damage grace period (`ObstacleManager.IsInDamageGracePeriod`) to prevent instant double-hits.
- **Anti-AFK Level Pacing (`ObstacleSpawnerSimple.cs`, `Level 1.unity`, `Starting Env_lv1.prefab`):**
  - Updated spawner bounds & rules: `lateralOffsetRange = (-4.6, 4.6)`, `verticalOffsetRange = (-1.2, 6.2)`, `maxStepLateral = 6.2`, `maxStepVertical = 4.6`, `minStepDistance = 4.2`, `ringScaleMultiplier = 0.72`.
  - Added `ObstacleSpawnerSimple.EnforceMinimumStep(...)` so consecutive rings are at least `4.2m` apart, updated `CenterGauntlet` to alternate opposite corners, and biased `CrystalHazard` closer to the ring-to-ring line (`±0.6..1.6m`).
  - Moved the 3 authored warmup rings in `Assets/Prefabs/Environment/Starting Env_lv1.prefab` off `x=0` to `(-3.4, 0.8, 89)`, `(3.5, 4.1, 22.4)`, `(-3.2, 3.8, -57.5)` at scale `0.78`.
- **Cliff Variation & Asset Cleanup:**
  - Added 2 new canyon segment variants (`Assets/Prefabs/Environment/Mid Env_lv1_B_ForestGorge.prefab`, `Mid Env_lv1_C_CrystalRidge.prefab`) wired into `Assets/Data/Levels/StormFly_lv 1.asset`, plus 6 Nicrom cliff props under `Assets/Prefabs/Environment/Props/Cliff*.prefab`.
  - Removed ~853 MB of unused imported/sandbox/legacy asset folders (relocating `Global Volume Profile.asset` to `Assets/Settings/` first; keeping active UI/VFX/Audio/Nicrom/Animal packs).

---

## 4. Modified & New Files Summary (Uncommitted)
- **Modified Scripts:** `AudioManager.cs`, `BirdCatalog.cs`, `HazardObstacle.cs`, `ObstacleManager.cs`, `ObstacleSpawnerSimple.cs`, `RingObstacle.cs`, `BirdTrailController.cs`, `BirdVisualLoader.cs`, `GameOverUI.cs`, `GameplayHUD.cs`, `CustomizationManager.cs`, `Assets/Editor/Tests/CoreGameplayTests.cs`
- **New Scripts:** `Assets/_Scripts/Core/DynamicSoundscapeController.cs`, `Assets/_Scripts/UI/Common/UIProgressBar.cs`
- **Modified Scenes/Prefabs/Data:** `Main Menu.unity`, `Level 1.unity`, `BirdCatalog.asset`, `StormFly_lv 1.asset`, `Starting Env_lv1.prefab`, `CrystalHazard.prefab`, `Player.prefab`, `BirdSkinCard.prefab`, `BirdWindTrail_Mat.mat`
- **New Assets:** `Assets/Art/Shaders/StormFly_VertexColorBird.shader`, `Assets/Art/Materials/StormEagle_Stylized_Mat.mat`, `Assets/Art/Materials/BirdSparkMote_Mat.mat`, `Assets/Art/Models/`, `Assets/Art/Textures/`, `Assets/Prefabs/Birds/`, `Assets/Prefabs/Environment/Mid Env_lv1_B_ForestGorge.prefab`, `Mid Env_lv1_C_CrystalRidge.prefab`, `Assets/Prefabs/Environment/Props/Cliff*.prefab`, `Assets/Settings/Global Volume Profile.asset`, `Assets/UI/Birds/Bird_{Bluebird,SnowOwl,Toucan,Vulture}.png`, `Assets/FinottiGames/`
- **Minor Cleanup Item:** Check stray untracked `Assets/Art/Materials/BirdS.meta` before staging/committing.

---

## 5. Verification Status
- **Compilation:** 0 C# compiler errors.
- **EditMode Tests (`Assets/Editor/Tests/CoreGameplayTests.cs`):** **27 / 27 Passed** via:
  ```powershell
  unity command --project-path "E:\UnityProjects\StormFlyAscent" test run --mode editor --filter StormFlyAscent --json
  ```
- **Play Mode Verified:**
  - `Main Menu.unity`: `Sky Pigeon` starter equipped (`STARTER BIRD`), Layer Lab stat bars clean, hollow gold selection outline on `BirdSkinCard`, `Spark Sparrow` (`UNLOCK (40 COINS)`), `Storm Eagle` (`UNLOCK CANYON VULTURE FIRST`).
  - `Level 1.unity`: `Sky Pigeon` spawns in-game; idle no-input flight fails `5/6` rings (`Lives=0`, triggers Game Over); active flight shows smooth wingtip trails with zero forward streaks; Game Over modal (`NextBirdProgressStrip`, `MissionsCard`, `ScoreCard`) verified cleanly.
- **Editor State:** `ready / stopped`, `runInBackground` override cleared.
- **PlayerPrefs Note:** Local test prefs currently have `EquippedSkin = "Sky Pigeon"`, `HighScore = 11224`, `PlayerCoins ≈ 8965` (`Skin_Storm Eagle_Unlocked` deleted).

---

## 5b. Review Fixes (2026-12-12)
- **Ring/hazard/coin detection used the wrong transform (critical, pre-existing).** Checks read the root `Player`, which only follows the spline centerline; steering moves the child `Player GFX`. Proven in play mode: a bird aimed at every ring center died in ~4 s with score 5. Fix:
  - `CoreMovementController.FlightBody` (= `playerTransform`, i.e. `Player GFX`) registers via `PlayerDetectionUtility.RegisterPlayer(root, flightBody)` in `Awake`.
  - `RingObstacle`, `HazardObstacle`, `CoinPickup` use `PlayerDetectionUtility.GetFlightBody()`. `GetOrFindPlayer()` / `IsPlayer()` remain for identity only.
  - `Player.prefab`: `SphereCollider` moved from the root to `Player GFX` (kinematic `Rigidbody` stays on the root), so coin triggers follow the bird.
  - Same probe after the fix: score ~5,900 in ~20 s.
- **Bank-aware ring check:** `RingObstacle.RotateIntoBirdFrame` rotates the crossing point into the bird's roll, so the wingspan ellipse follows a 30° bank.
- **Grace window:** `ObstacleManager.HandleFailure` returns `false` when a hit is absorbed, and `OnObstacleInteraction(false)` is then skipped (no stumble or HUD damage without a life lost).
- **Legacy save migration:** `CustomizationManager.MigrateLegacyProgression` (runs once, key `ProgressionV2Migrated`) re-grants Storm Eagle to saves from the old free-Storm-Eagle catalog.
- **No scene lookups in new code:** `GameplayHUD.birdVisualLoader` and `DynamicSoundscapeController.movementController` are serialized and wired in `Level 1.unity`.
- **Allocation cuts:** `BirdTrailController` reuses its particle buffer and list on origin reset; `ObstacleSpawnerSimple.EnforceMinimumStep` no longer allocates per ring.
- **Cliff props:** they keep their prefab's scale, multiplied by a random factor.
- **Cleanup:** `runInBackground` is back to 0; the empty `Assets/Art/Materials/BirdS` folder is deleted.
- **Tests:** 33/33 pass (6 new). Console clean.
- **Open:**
  - `Assets/FinottiGames/` (37 MB, untracked) is unreferenced: keep or delete?
  - `RPG CRYSTALS/URP/Materials URP/Crystal 1-6.mat` point at deleted `SHARED TEXTURES` (188 MB). Only Level 2 and `StormFly_lv 3` use them, and neither is in the build.
  - Skipping a ring entirely costs nothing; confirm that's intended.
  - 35 `Find*` calls and several singletons remain in committed code.

## 5c. Cleanup, Flow & Dynamic Pacing (2026-12-12, pushed)
- **Unused asset purge (`1eb0be31`):** removed every asset not reachable from the build scenes, Resources, project settings or level/bird data (~1.6 GB). This included Level 2, StormFly_lv 3/Test, `FinottiGames`, demo content, docs and unused shaders. Layer Lab GUI Pro-CasualGame sprites and fonts were kept for UI work. Verified: 0 missing references.
- **Dynamic level pacing:** `Assets/_Scripts/Level/FlightPacingDirector.cs` is a plain C# planner, serialized on `ObstacleSpawnerSimple` as `pacing`. It provides:
  - an exponential difficulty ramp after 2 warm-up segments;
  - a breather segment every 5 (large static rings, no hazards, extra coins, more special rings);
  - adaptation to the last 10 ring/hazard results (eases up to −0.25, pushes up to +0.15);
  - a shuffle bag of flight patterns that unlock with difficulty and never repeat back to back;
  - ring scale, spacing, moving-ring chance, hazard rate and split-gate chance scaled by difficulty.
  `usePacingDirector = false` restores the legacy three-tier steps.
- **Onboarding:** `ObstacleManager` forgives the first 2 failures within a run's first 4 obstacles and shows a "STEER THROUGH THE RINGS!" callout (play mode only; the rule is `ShouldForgiveWarmupFailure`).
- **Loading → countdown:** `GameStartManager` waits (capped at 4 s) for `LoadingScreenManager` to finish fading before the countdown, so the countdown is visible. `MenuSceneManager.simulateProgress` is off in Main Menu.
- **Volume icons:** `VolumeIconSwitcher` keeps Music/SFX icons in sync with their sliders (Main Menu settings and advanced settings, Level 1 pause menu). Music previously always showed "muted".
- **Editor note:** the Game view now has a "Portrait 1080x1920" preset; use it for UI checks.
- **Tests:** 39/39.

## 5d. Hit Detection, Dependency Cleanup & UI Polish (2026-12-12, pushed as `ae7c2a4b`)

### Hit detection

- **`FlightHitbox`** (on `Player GFX`) is the bird's collision shape: an ellipsoid.
  - It fits itself to the equipped bird by measuring the animated mesh once the run starts. Measuring during the countdown is avoided because the rig is in its folded rest pose then.
  - The fit uses the widest wingspan sample, the median body height and length, and per-axis forgiveness (0.72 / 0.85 / 0.80).
  - Before the fix, the old test point sat ~0.7 units above the visible bird.
- **`FlightHitGeometry`** holds the pure math, with unit tests:
  - Rings use an exact projected-ellipsoid reach. It accounts for roll, yaw and pitch, and the body's length. The old radial shortcut under-reported diagonal wingtip reach.
  - Spires use a swept ellipsoid-vs-cylinder test along the spire's own axis, so wingtips count and fast flight cannot tunnel.
  - Coins use a swept segment test.
- **Detection timing:** all detection runs in `LateUpdate`, so it sees the same frame's runner, steering and obstacle motion.
- **Physics triggers no longer score.**
- **Near-miss fix:** it now measures along the bird's travel direction. It used to use the spinning spire's `forward`, which made it fire at random.
- **Ring radii** (4.49 / 6.03) and the **spire size** were checked against their meshes.

### Dependencies

- **`Find*` calls:** zero remain in `Assets/_Scripts`.
- **`GameplayContext`:** `ObstacleSpawnerSimple` builds it from serialized scene references and injects it into everything it spawns, including hand-authored segment rings.
- **Removed scene singletons:** `ObstacleManager`, `MissionManager`, `ImpactFeedbackManager`, `CameraShake` and `SettingsManager` are no longer singletons. Consumers use wired `[SerializeField]` references, and the auto-create hooks are gone.
- **Haptics:** `HapticFeedback` became the static `Haptics`. It works in the menu too, light pulses are 25 ms, and the vibrator handle is cached.
- **Remaining app-lifetime services:** `AudioManager`, `UIAudioManager`, `ObjectPool`, `LoadingScreenManager` and `MenuSceneManager` still have `Instance`. They no longer search the scene when missing.
- **Self-registration:** `MainMenuManager` registers with `MenuSceneManager` in `Start`.
- **21 unused scripts deleted:** the legacy Character stack and state machine, debug testers, menu setup helpers, `RingBorderCollider`, `ObstacleDebugger`, which logged on every spawned ring, `PauseButton` and others.

### UI

- **Settings switches:** Gyro and Vibration now show the saved value via `ImageToggle.SetValueWithoutNotify`. Before, Vibration always showed OFF although it defaults to ON.
- **Pause menu:** uses the same saved settings and defaults as the menu. Before, it used a different default volume.
- **Birds panel:** the showcase card fills the empty band and the portrait is larger (268 → 330).
- **Wing trails:** thinner, shorter and fainter (width 0.30 → 0.18, life 0.4 → 0.22 s, alpha 0.85 → 0.5). Storm Surge stays bright.

### Tests

45/45.

## 5e. Title Screen, Menu Transition & One-Panel Settings (2026-12-12)

### Title screen
- **Tap anywhere:** `SplashScreenManager` polls the Input System directly (touch, mouse, pen, any key, gamepad South/Start), so a tap on any part of the screen opens the menu. It ignores input for the first 0.35 s.
- **Prompt:** "TAP ANYWHERE TO START" pulses until the player taps.
- **Transition:** the prompt pops and fades, the logo glides up into its menu position, and the backdrop zooms in. The main menu starts revealing partway through the glide, so the two screens overlap instead of cutting.

### Main menu entrance
- `MainMenuManager.ShowMainMenuFromTitle()` drops the top bar in and raises the bottom buttons with staggered delays.
- Buttons stay locked until the entrance finishes (0.65 s), so a second tap cannot open a panel mid-animation.
- **Popups:** Settings and Birds now scale only the popup card (`settingsPopup` / `customizationPopup`) and fade the dim layer. The dim always covers the whole screen; before, it scaled with the card and showed its edges.

### Settings: one panel
- **Everything is in one popup:** the separate "Advanced Settings" popup and its button are gone.
- **Layout:** three sections.
  - AUDIO: Sound FX, Music.
  - CONTROLS: Gyro Control, Sensitivity (0.5–2.0x with a live readout), Invert Y.
  - GAME: Vibration, Graphics (Low / Med / High).
- **Rows:** every row uses the same layout: icon, left-aligned label, control on the right.
- **Taller popup:** it now uses the band that was empty above it.
- **Version:** shown in the footer.
- **Wiring:** Sensitivity, Invert Y and Graphics were never connected before. All three now save and apply.
- **Graphics control:** `OptionSelector` (new, `UI/Common`) is a reusable segmented control. A saved graphics choice wins over `GameInitializer`'s device-tier default.
- **Switches:** the whole switch is tappable, not just the handle.

### Tests
45/45. Compiles with 0 warnings.

## 6. Suggested Next Steps
1. **Stage & Commit in Logical Chunks** when the user asks (e.g., (a) unused asset cleanup, (b) cliff variants + props + audio, (c) 11-bird catalog + vertex-color birds + Eagle texture rework, (d) Pigeon-first unlock hierarchy + Layer Lab UI overhaul + trail/anti-AFK fixes + tests). Remember: never add AI/Co-Authored-By trailers.
2. **Polish Remaining UI Screens with Layer Lab `GUI Pro-CasualGame`:**
   - `Level 1` `Pause Menu` sliders (`Group_Left`) & HUD pills (`ScorePill`, `CoinsPill`, `LivesRow`) for 100% visual consistency.
   - Verify `Pause Menu` visually in Play Mode (it shares `Popup01_Single_Navy` already, worth a screenshot check).
3. **Gameplay & Mobile Device Testing:**
   - Test an actual Android IL2CPP ARM64 build on device (frame pacing, touch joystick feel, gyro toggle, safe area on notched screens, and unlock progression flow from a fresh install with 0 coins & 0 score).
4. **Additional Polish Ideas:**
   - Add a visual unlock celebration (VFX burst + fanfare) when unlocking a new bird in `CustomizationManager`.
   - Add 3D live-rotating bird preview or wing-flap animation on the Skin Menu showcase.
   - Add more biome-specific obstacles/powerups (e.g., wind gusts, coin rings, moving split gates) at higher score zones.
