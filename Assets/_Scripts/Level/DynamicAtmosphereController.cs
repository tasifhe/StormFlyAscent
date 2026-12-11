using UnityEngine;

/// <summary>
/// Smoothly shifts canyon fog and directional lighting from Crisp Day -> Sunset Gold -> Electric Storm
/// as score climbs or during Storm Surge.
/// </summary>
public class DynamicAtmosphereController : MonoBehaviour
{
    [Header("Lighting Reference")]
    [SerializeField] private Light directionalLight;

    [Header("Stage 1: Sunset Gold (300-699)")]
    [SerializeField] private Color sunsetFogColor = new Color(0.847f, 0.588f, 0.376f, 1f);
    [SerializeField] private Color sunsetAmbientColor = new Color(0.62f, 0.45f, 0.38f, 1f);
    [SerializeField] private Color sunsetLightColor = new Color(1f, 0.816f, 0.541f, 1f);

    [Header("Stage 2: Electric Storm (700+ / Surge)")]
    [SerializeField] private Color stormFogColor = new Color(0.176f, 0.231f, 0.431f, 1f);
    [SerializeField] private Color stormAmbientColor = new Color(0.24f, 0.31f, 0.52f, 1f);
    [SerializeField] private Color stormLightColor = new Color(0.651f, 0.784f, 1f, 1f);

    [Header("Blending")]
    [SerializeField] private float blendSpeed = 1.6f;

    private Color dayFogColor;
    private Color dayAmbientColor;
    private Color dayLightColor;
    private float baseLightIntensity = 1f;

    private void Awake()
    {
        dayFogColor = RenderSettings.fogColor;
        dayAmbientColor = RenderSettings.ambientLight;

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

        Color targetFog = dayFogColor;
        Color targetAmbient = dayAmbientColor;
        Color targetLight = dayLightColor;
        float targetIntensity = baseLightIntensity;

        if (score >= 700 || surge)
        {
            targetFog = stormFogColor;
            targetAmbient = stormAmbientColor;
            targetLight = stormLightColor;
            float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 4.2f)), 8f) * (surge ? 0.45f : 0.2f);
            targetIntensity = baseLightIntensity + pulse;
        }
        else if (score >= 300)
        {
            targetFog = sunsetFogColor;
            targetAmbient = sunsetAmbientColor;
            targetLight = sunsetLightColor;
            targetIntensity = baseLightIntensity * 1.05f;
        }

        float t = 1f - Mathf.Exp(-blendSpeed * Time.deltaTime);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFog, t);
        RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, targetAmbient, t);

        if (directionalLight != null)
        {
            directionalLight.color = Color.Lerp(directionalLight.color, targetLight, t);
            directionalLight.intensity = Mathf.Lerp(directionalLight.intensity, targetIntensity, t * 2f);
        }
    }
}
