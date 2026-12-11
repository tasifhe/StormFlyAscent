using UnityEngine;

/// <summary>
/// Smoothly shifts canyon fog, skybox tint/exposure/drift, ambient light, and directional sun
/// across 4 atmospheric zones (Azure Canyon -> Sunset Canyon -> Thunder Gorge -> Vortex Peak).
/// </summary>
public class DynamicAtmosphereController : MonoBehaviour
{
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int RotationId = Shader.PropertyToID("_Rotation");

    [Header("Lighting Reference")]
    [SerializeField] private Light directionalLight;

    [Header("Stage 0: Azure Canyon (0-799)")]
    [SerializeField] private Color daySkyboxTint = new Color(0.55f, 0.58f, 0.62f, 1f);
    [SerializeField] private float daySkyboxExposure = 1.15f;

    [Header("Stage 1: Sunset Canyon (800-1999)")]
    [SerializeField] private Color sunsetFogColor = new Color(0.847f, 0.588f, 0.376f, 1f);
    [SerializeField] private Color sunsetAmbientColor = new Color(0.62f, 0.45f, 0.38f, 1f);
    [SerializeField] private Color sunsetLightColor = new Color(1f, 0.816f, 0.541f, 1f);
    [SerializeField] private Color sunsetSkyboxTint = new Color(0.72f, 0.45f, 0.34f, 1f);
    [SerializeField] private float sunsetSkyboxExposure = 1.05f;

    [Header("Stage 2: Thunder Gorge (2000-3999)")]
    [SerializeField] private Color stormFogColor = new Color(0.176f, 0.255f, 0.44f, 1f);
    [SerializeField] private Color stormAmbientColor = new Color(0.26f, 0.34f, 0.54f, 1f);
    [SerializeField] private Color stormLightColor = new Color(0.68f, 0.82f, 1f, 1f);
    [SerializeField] private Color stormSkyboxTint = new Color(0.28f, 0.38f, 0.58f, 1f);
    [SerializeField] private float stormSkyboxExposure = 0.88f;

    [Header("Stage 3: Vortex Peak (4000+)")]
    [SerializeField] private Color vortexFogColor = new Color(0.14f, 0.22f, 0.44f, 1f);
    [SerializeField] private Color vortexAmbientColor = new Color(0.22f, 0.30f, 0.52f, 1f);
    [SerializeField] private Color vortexLightColor = new Color(0.74f, 0.86f, 1f, 1f);
    [SerializeField] private Color vortexSkyboxTint = new Color(0.24f, 0.34f, 0.62f, 1f);
    [SerializeField] private float vortexSkyboxExposure = 0.92f;

    [Header("Blending & Sky Motion")]
    [SerializeField] private float blendSpeed = 0.65f;
    [SerializeField] private float skyRotationSpeed = 0.8f;

    private Color dayFogColor;
    private Color dayAmbientColor;
    private Color dayLightColor;
    private float baseLightIntensity = 1f;

    private Material originalSkybox;
    private Material runtimeSkybox;
    private float skyRotationAngle = 0f;
    private int announcedZoneIndex = 0;

    private void Awake()
    {
        dayFogColor = RenderSettings.fogColor;
        dayAmbientColor = RenderSettings.ambientLight;

        if (RenderSettings.skybox != null)
        {
            originalSkybox = RenderSettings.skybox;
            runtimeSkybox = new Material(originalSkybox);
            runtimeSkybox.name = originalSkybox.name + " (Runtime)";
            if (runtimeSkybox.HasProperty(RotationId))
                skyRotationAngle = runtimeSkybox.GetFloat(RotationId);
            RenderSettings.skybox = runtimeSkybox;
        }

        if (directionalLight == null)
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    directionalLight = lights[i];
                    break;
                }
            }
        }

        if (directionalLight != null)
        {
            dayLightColor = directionalLight.color;
            baseLightIntensity = directionalLight.intensity;
        }
    }

    private void OnDestroy()
    {
        if (originalSkybox != null && RenderSettings.skybox == runtimeSkybox)
            RenderSettings.skybox = originalSkybox;

        if (runtimeSkybox != null)
            Destroy(runtimeSkybox);
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f)
            return;

        int score = 0;
        bool surge = false;
        if (ObstacleManager.Instance != null)
        {
            score = ObstacleManager.Instance.GetStats().score;
            surge = ObstacleManager.Instance.IsStormSurgeActive;
        }

        int scoreZone = EvaluateZoneIndex(score);
        if (scoreZone > announcedZoneIndex && ObstacleManager.Instance != null)
        {
            announcedZoneIndex = scoreZone;
            AnnounceZoneTransition(scoreZone);
        }

        Color targetFog = dayFogColor;
        Color targetAmbient = dayAmbientColor;
        Color targetLight = dayLightColor;
        float targetIntensity = baseLightIntensity;
        Color targetSkyTint = daySkyboxTint;
        float targetSkyExposure = daySkyboxExposure;

        if (score >= 4000)
        {
            targetFog = vortexFogColor;
            targetAmbient = vortexAmbientColor;
            targetLight = vortexLightColor;
            targetSkyTint = vortexSkyboxTint;
            targetSkyExposure = vortexSkyboxExposure;
            float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 4.5f)), 8f) * 0.25f;
            targetIntensity = baseLightIntensity + pulse;
        }
        else if (score >= 2000)
        {
            targetFog = stormFogColor;
            targetAmbient = stormAmbientColor;
            targetLight = stormLightColor;
            targetSkyTint = stormSkyboxTint;
            targetSkyExposure = stormSkyboxExposure;
            float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 4.0f)), 8f) * 0.20f;
            targetIntensity = baseLightIntensity + pulse;
        }
        else if (score >= 800)
        {
            targetFog = sunsetFogColor;
            targetAmbient = sunsetAmbientColor;
            targetLight = sunsetLightColor;
            targetSkyTint = sunsetSkyboxTint;
            targetSkyExposure = sunsetSkyboxExposure;
            targetIntensity = baseLightIntensity * 1.05f;
        }

        // Storm Surge adds crisp electric highlights & intensity pulse without overriding the active biome
        if (surge)
        {
            targetLight = Color.Lerp(targetLight, new Color(0.85f, 0.96f, 1f, 1f), 0.35f);
            float surgePulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 5.0f)), 6f) * 0.25f;
            targetIntensity += surgePulse;
        }

        float t = 1f - Mathf.Exp(-blendSpeed * Time.deltaTime);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFog, t);
        RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, targetAmbient, t);

        if (directionalLight != null)
        {
            directionalLight.color = Color.Lerp(directionalLight.color, targetLight, t);
            directionalLight.intensity = Mathf.Lerp(directionalLight.intensity, targetIntensity, t * 2f);
        }

        if (runtimeSkybox != null)
        {
            if (runtimeSkybox.HasProperty(TintId))
                runtimeSkybox.SetColor(TintId, Color.Lerp(runtimeSkybox.GetColor(TintId), targetSkyTint, t));
            if (runtimeSkybox.HasProperty(ExposureId))
                runtimeSkybox.SetFloat(ExposureId, Mathf.Lerp(runtimeSkybox.GetFloat(ExposureId), targetSkyExposure, t));
            if (runtimeSkybox.HasProperty(RotationId))
            {
                skyRotationAngle = Mathf.Repeat(skyRotationAngle + skyRotationSpeed * Time.deltaTime, 360f);
                runtimeSkybox.SetFloat(RotationId, skyRotationAngle);
            }
        }
    }

    public static int EvaluateZoneIndex(int score)
    {
        if (score >= 4000) return 3;
        if (score >= 2000) return 2;
        if (score >= 800) return 1;
        return 0;
    }

    private static void AnnounceZoneTransition(int zoneIndex)
    {
        if (ObstacleManager.Instance == null)
            return;

        switch (zoneIndex)
        {
            case 1:
                ObstacleManager.Instance.TriggerSpecialCallout("SUNSET CANYON!", new Color(1f, 0.72f, 0.30f, 1f));
                break;
            case 2:
                ObstacleManager.Instance.TriggerSpecialCallout("THUNDER GORGE!", new Color(0.33f, 0.84f, 1f, 1f));
                break;
            case 3:
                ObstacleManager.Instance.TriggerSpecialCallout("VORTEX PEAK!", new Color(0.45f, 0.68f, 1f, 1f));
                break;
        }
    }
}
