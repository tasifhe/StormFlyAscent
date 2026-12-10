using UnityEngine;

/// <summary>
/// MOBILE OPTIMIZATION GUIDE FOR STORM FLY ASCENT
/// This file contains all Unity Editor settings you need to configure for optimal mobile performance
/// Keep this file in your project as a reference
/// </summary>
public class MobileOptimizationGuide : MonoBehaviour
{
    /*
    ═══════════════════════════════════════════════════════════════════════
    📱 UNITY PROJECT SETTINGS - MOBILE OPTIMIZATION CHECKLIST
    ═══════════════════════════════════════════════════════════════════════
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 1. PLAYER SETTINGS (Edit → Project Settings → Player)              │
    └─────────────────────────────────────────────────────────────────────┘
    
    ✅ OTHER SETTINGS:
       • Color Space: Linear (better visuals, modern devices support it)
       • Auto Graphics API: UNCHECK (manual control)
       • Graphics APIs: Vulkan, OpenGLES3 (remove OpenGLES2 if targeting modern devices)
       • Scripting Backend: IL2CPP (faster, better optimization)
       • API Compatibility Level: .NET Standard 2.1
       • Target Architectures: ARM64 (required for Play Store)
       • Managed Stripping Level: High (reduces build size significantly)
       • Script Call Optimization: Fastest (reduces overhead)
    
    ✅ RENDERING:
       • Static Batching: ✓ ON
       • Dynamic Batching: ✓ ON
       • GPU Skinning: ✓ ON (if using animated characters)
       • Lightmap Streaming: ✓ ON
       • Prebake Collision Meshes: ✓ ON
    
    ✅ OPTIMIZATION:
       • Accelerometer Frequency: 30Hz (reduce if not using gyro heavily)
       • Optimize Mesh Data: ✓ ON
       • Optimize Frame Pacing: ✓ ON
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 2. QUALITY SETTINGS (Edit → Project Settings → Quality)            │
    └─────────────────────────────────────────────────────────────────────┘
    
    Create 3 Quality Presets: "Low", "Medium", "High"
    
    🎯 LOW (For old/budget devices):
       • Pixel Light Count: 1
       • Texture Quality: Half Res
       • Anisotropic Textures: Disabled
       • Anti Aliasing: Disabled
       • Soft Particles: OFF
       • Shadows: Disable Shadows
       • Shadow Resolution: Low
       • Shadow Projection: Stable Fit
       • Shadow Distance: 20
       • Shadow Cascades: No Cascades
       • Realtime Reflection Probes: OFF
       • Vsync: Don't Sync (use Application.targetFrameRate instead)
    
    🎮 MEDIUM (Recommended Default):
       • Pixel Light Count: 2
       • Texture Quality: Full Res
       • Anisotropic Textures: Per Texture
       • Anti Aliasing: 2x MSAA
       • Soft Particles: ON
       • Shadows: Hard Shadows Only
       • Shadow Resolution: Medium
       • Shadow Distance: 50
       • Shadow Cascades: Two Cascades
       • Vsync: Don't Sync
    
    💎 HIGH (For flagship devices):
       • Pixel Light Count: 3
       • Texture Quality: Full Res
       • Anisotropic Textures: Forced On
       • Anti Aliasing: 4x MSAA
       • Soft Particles: ON
       • Shadows: All
       • Shadow Resolution: High
       • Shadow Distance: 75
       • Shadow Cascades: Four Cascades
       • Vsync: Don't Sync
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 3. GRAPHICS SETTINGS (Edit → Project Settings → Graphics)          │
    └─────────────────────────────────────────────────────────────────────┘
    
    ✅ RENDERING:
       • Transparency Sort Mode: Perspective
       • Instancing Variants: ✓ ON
       • Keep Loaded Shaders Alive: ✓ ON (prevents stuttering)
    
    ✅ SHADER STRIPPING:
       • Lightmap Modes: Baked Non Directional (if not using realtime)
       • Fog Modes: Strip unused
       • Instancing Variants: Strip Unused
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 4. PHYSICS SETTINGS (Edit → Project Settings → Physics)            │
    └─────────────────────────────────────────────────────────────────────┘
    
    ✅ OPTIMIZE:
       • Fixed Timestep: 0.02 (50 FPS physics, good balance)
       • Maximum Allowed Timestep: 0.1
       • Default Solver Iterations: 6 (reduce if no complex physics)
       • Default Solver Velocity Iterations: 1
       • Auto Sync Transforms: OFF (enable only if needed)
       • Reuse Collision Callbacks: ✓ ON
       • Layer Collision Matrix: Disable unnecessary collision pairs
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 5. AUDIO SETTINGS (Edit → Project Settings → Audio)                │
    └─────────────────────────────────────────────────────────────────────┘
    
    ✅ MOBILE AUDIO:
       • Default Speaker Mode: Stereo
       • DSP Buffer Size: Best Performance
       • Virtual Voice Count: 64 (reduce if not using many sounds)
       • Real Voice Count: 32
       • Sample Rate: 24000 Hz (lower sample rate for mobile)
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 6. TIME SETTINGS (Edit → Project Settings → Time)                  │
    └─────────────────────────────────────────────────────────────────────┘
    
    ✅ FRAMERATE:
       • Fixed Timestep: 0.02 (50Hz physics)
       • Maximum Allowed Timestep: 0.1
       • Maximum Particle Timestep: 0.03
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 7. TEXTURE IMPORT SETTINGS                                          │
    └─────────────────────────────────────────────────────────────────────┘
    
    For EACH texture in your project:
    
    📱 ANDROID PLATFORM OVERRIDE:
       • Max Size: 2048 (or 1024 for UI)
       • Resize Algorithm: Mitchell
       • Format: ASTC 6x6 (best quality/size balance for Android)
         - UI: ASTC 4x4 or RGBA 16 bit
         - Textures with alpha: ASTC 6x6
         - Textures without alpha: ASTC 8x8
       • Compression: High Quality
       • Use Crunch Compression: Only for textures loaded at runtime
    
    ✅ GENERAL SETTINGS:
       • Generate Mip Maps: ✓ ON (for 3D textures)
       • Mip Maps: OFF for UI textures
       • Read/Write Enabled: OFF (saves memory)
       • Streaming Mip Maps: ON for large textures
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 8. AUDIO CLIP IMPORT SETTINGS                                       │
    └─────────────────────────────────────────────────────────────────────┘
    
    📱 ANDROID PLATFORM:
       • Load Type:
         - Music/Long Sounds: Streaming
         - Short SFX: Decompress On Load
         - UI Sounds: Compressed In Memory
       • Compression Format: Vorbis
       • Quality: 70% (good balance)
       • Sample Rate: 22050 Hz (mobile standard)
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 9. BUILD SETTINGS                                                    │
    └─────────────────────────────────────────────────────────────────────┘
    
    ✅ ANDROID BUILD:
       • Compression Method: LZ4 (faster load times vs default)
       • Development Build: OFF (for release)
       • Script Debugging: OFF
       • Deep Profiling: OFF
       • Autoconnect Profiler: OFF
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 10. SCENE OPTIMIZATION CHECKLIST                                    │
    └─────────────────────────────────────────────────────────────────────┘
    
    ✅ UI CANVAS:
       • Set UI elements that don't interact to "Raycast Target: OFF"
       • Use Canvas Groups for fading (more efficient than animating alpha)
       • Split UI into multiple canvases (static vs dynamic)
       • Use Rect Mask 2D instead of Mask component
    
    ✅ LIGHTING:
       • Use Baked Lighting where possible
       • Limit Realtime Lights to 1-2 per scene
       • Use Light Probes for dynamic objects
       • Disable shadows for distant lights
    
    ✅ CAMERA:
       • Set Clipping Planes appropriately (Near: 0.3, Far: 500)
       • Use Occlusion Culling for complex scenes
       • Disable HDR if not needed
       • Disable MSAA if targeting low-end devices
    
    ✅ GARBAGE COLLECTION:
       • Use Object Pooling (already implemented in this project!)
       • Avoid string concatenation in Update loops
       • Cache component references in Awake/Start
       • Avoid frequent Instantiate/Destroy calls
       • Use StringBuilder for dynamic text
    
    ┌─────────────────────────────────────────────────────────────────────┐
    │ 11. ADDITIONAL RUNTIME OPTIMIZATIONS (Add to GameInitializer)      │
    └─────────────────────────────────────────────────────────────────────┘
    
    Add this code to your GameInitializer.cs Awake():
    
        // Set target framerate based on device
        #if UNITY_ANDROID || UNITY_IOS
            // Detect device tier and set appropriate framerate
            if (SystemInfo.systemMemorySize > 6000) // 6GB+ RAM = flagship
            {
                // Try to match screen refresh rate (90Hz, 120Hz, etc.)
                int refreshRate = Screen.currentResolution.refreshRate;
                Application.targetFrameRate = refreshRate > 60 ? refreshRate : -1; // Uncapped if no high refresh display
            }
            else if (SystemInfo.systemMemorySize > 3000) // 3-6GB RAM = mid-range
            {
                Application.targetFrameRate = 60; // Cap at 60 for mid-range
            }
            else // Budget devices
            {
                Application.targetFrameRate = 30; // Cap at 30 for budget
            }
        #else
            // Desktop/Editor: Uncapped or match refresh rate
            Application.targetFrameRate = -1; // Uncapped
        #endif
        
        // Never sleep (prevents throttling)
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        
        // Set quality based on device
        if (SystemInfo.systemMemorySize < 3000)
            QualitySettings.SetQualityLevel(0, true); // Low
        else if (SystemInfo.systemMemorySize < 6000)
            QualitySettings.SetQualityLevel(1, true); // Medium
        else
            QualitySettings.SetQualityLevel(2, true); // High
    
    ═══════════════════════════════════════════════════════════════════════
    📊 PERFORMANCE PROFILING TIPS
    ═══════════════════════════════════════════════════════════════════════
    
    1. Use Unity Profiler on device:
       - Build & Run with Development Build enabled
       - Use Autoconnect Profiler
       - Check CPU, GPU, Memory, and Rendering tabs
    
    2. Target Performance Goals:
       - 60 FPS on flagship devices (16.6ms frame time)
       - 30-45 FPS on mid-range devices (22-33ms frame time)
       - Memory usage under 500MB for low-end devices
       - Less than 500 draw calls per frame
       - Less than 100k vertices per frame
    
    3. Common Bottlenecks:
       - Too many UI raycasts (disable Raycast Target on static UI)
       - Unoptimized textures (use ASTC compression)
       - Too many realtime lights (use baked lighting)
       - GC spikes (use Object Pooling, avoid allocations in Update)
       - Physics overhead (reduce Fixed Timestep frequency)
    
    ═══════════════════════════════════════════════════════════════════════
    ✅ CODE OPTIMIZATIONS ALREADY IMPLEMENTED IN THIS PROJECT:
    ═══════════════════════════════════════════════════════════════════════
    
    ✓ Object Pooling system (ObjectPool.cs)
    ✓ StringBuilder for dynamic text (GameplayHUD.cs)
    ✓ Cached component references (all scripts)
    ✓ LOD system for obstacle movement (ObstacleMovement.cs)
    ✓ Input smoothing and optimization (CharacterInput.cs)
    ✓ Efficient event subscription (GameplayHUD.cs)
    ✓ Minimal Update loops
    ✓ Async scene loading with loading screen
    
    ═══════════════════════════════════════════════════════════════════════
    */
}
