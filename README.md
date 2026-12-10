# StormFly Ascent

> **Soar through a deadly, procedurally generated storm as an eagle dodging rings and dynamic hazards.**

StormFly Ascent is a 3D infinite flying runner built in **Unity 6 (URP)** for mobile (Android IL2CPP / ARM64) and desktop. Players pilot an eagle along a procedurally generated spline corridor, steering through static and oscillating rings to build score combos while avoiding collisions.

---

## 🎮 Key Features

*   **Procedural Level Generation:** Infinite spline-based corridor generation powered by Dreamteck Forever & Splines.
*   **Dual Control Schemes:**
    *   **Tilt / Accelerometer Controls:** Steer horizontally by tilting your mobile device (Input System backend).
    *   **Touch Joystick & Keyboard:** On-screen `DynamicJoystick` for mobile and `WASD` / Arrow Keys on desktop.
*   **Ring Accuracy & Combo System:** Fly close to ring centers to earn combo multipliers and coins, with 3-strike game over tracking.
*   **Adaptive Mobile Performance:** Device-tier quality and frame-rate scaling (`GameInitializer`), `ObjectPool`, and UI raycast optimization (`UIRaycastOptimizer`).
*   **UI & Audio Flow:** Splash screen, main menu, settings (audio, quality, sensitivity, Y-invert, vibration, gyro), customization shop, async loading screen, countdown, pause menu, and game-over flow.

## 🕹️ Controls

### Mobile
*   **Steer:** On-screen Joystick and/or Device Tilt (configurable in Settings / Pause Menu).
*   **Navigate UI:** Touch interaction.

### Desktop / Editor
*   **Steer:** `WASD` or Arrow Keys (plus on-screen Joystick via mouse).
*   **Pause:** `Escape`
*   **FPS Overlay Toggle:** `F1` (or 3-finger tap on mobile).

## 🛠️ Technical Overview

Built with **Unity 6 (`6000.3.30f1`)** and **Universal Render Pipeline (URP 17.3)**:

*   **Dreamteck Splines & Forever:** Powers infinite procedural path generation and spline-aligned player movement (`Runner`, `ProjectedPlayer`).
*   **Animancer:** Clip-based transitions between eagle flapping and gliding animations.
*   **DOTween:** Smooth, unscaled-time UI transitions and feedback animations.
*   **Unity Input System:** Unified touch, accelerometer/gyro, and keyboard input.

## 🚀 Project Structure

*   `Assets/Scenes/Main Menu.unity` — Entry scene (Index 0)
*   `Assets/Scenes/Levels/Level 1.unity` — Main gameplay level (Index 1)
*   `Assets/Prefabs/Player.prefab` — Eagle player prefab (`CoreMovementController`, `CoreCameraController`, `CharacterAnimation`, `Runner`)
*   `Assets/_Scripts/` — Core, Camera, Level, Performance, Player, UI, and Debug scripts
