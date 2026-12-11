using System.Collections.Generic;
using UnityEngine;

public enum BirdPerkType
{
    None,
    LongerSurge,
    WiderPerfectWindow,
    CoinMagnet,
    StartWithShield,
    FasterSurgeCharge,
    ExtraHeart,
    StormScoreMaster
}

/// <summary>
/// Serializable definition for a playable Storm Bird skin, preview, stats, passive perk, and 3D rig.
/// </summary>
[System.Serializable]
public class BirdSkin
{
    public string skinName;
    public string shortName;
    [TextArea(2, 4)]
    public string description;
    public BirdPerkType perkType = BirdPerkType.None;
    public string perkSummary = "";
    public Sprite previewImage;
    public GameObject birdPrefab;
    public AnimationClip flappingClip;
    public AnimationClip glideClip;
    public int cost;
    public bool isUnlocked;
    public Color accentColor = Color.white;

    [Range(0.1f, 1f)] public float speedStat = 0.7f;
    [Range(0.1f, 1f)] public float agilityStat = 0.7f;
    [Range(0.1f, 1f)] public float stabilityStat = 0.7f;
    public float modelScale = 2.36f;
}

/// <summary>
/// Central ScriptableObject roster of playable Storm Birds shared between Main Menu and gameplay.
/// </summary>
[CreateAssetMenu(fileName = "BirdCatalog", menuName = "StormFly/Bird Catalog")]
public class BirdCatalog : ScriptableObject
{
    public List<BirdSkin> birds = new List<BirdSkin>();

    public BirdSkin GetBirdByName(string skinName)
    {
        if (birds == null || birds.Count == 0)
            return null;

        if (!string.IsNullOrEmpty(skinName))
        {
            for (int i = 0; i < birds.Count; i++)
            {
                if (birds[i] != null && birds[i].skinName == skinName)
                    return birds[i];
            }
        }

        return birds[0];
    }

    /// <summary>
    /// Returns the lowest-cost locked bird in the catalog, or null if all are unlocked.
    /// </summary>
    public BirdSkin GetNextLockedBird()
    {
        if (birds == null || birds.Count == 0)
            return null;

        BirdSkin best = null;
        for (int i = 0; i < birds.Count; i++)
        {
            BirdSkin candidate = birds[i];
            if (candidate == null || candidate.isUnlocked)
                continue;
            if (CustomizationManager.IsSkinUnlocked(candidate.skinName))
                continue;

            if (best == null || candidate.cost < best.cost)
                best = candidate;
        }

        return best;
    }
}
