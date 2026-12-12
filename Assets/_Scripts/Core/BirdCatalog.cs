using System;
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

public enum BirdFamily
{
    Starter = 0,
    Songbird = 1,
    Coastal = 2,
    Tropical = 3,
    Nocturnal = 4,
    Raptor = 5
}

public enum BirdUnlockStatus
{
    Unlocked,
    NeedsPrerequisite,
    NeedsScore,
    NeedsCoins,
    Purchasable
}

/// <summary>
/// Serializable definition for a playable Storm Bird skin, preview, stats, passive perk, progression gate, and 3D rig.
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

    [Header("Unlock Hierarchy")]
    public BirdFamily family = BirdFamily.Starter;
    public int unlockTier = 0;
    public string requiresSkinName = "";
    public int requiredBestScore = 0;

    [Range(0.1f, 1f)] public float speedStat = 0.7f;
    [Range(0.1f, 1f)] public float agilityStat = 0.7f;
    [Range(0.1f, 1f)] public float stabilityStat = 0.7f;
    public float modelScale = 2.36f;

    public bool IsStarter => cost <= 0 && string.IsNullOrEmpty(requiresSkinName);
}

/// <summary>
/// Central ScriptableObject roster of playable Storm Birds shared between Main Menu and gameplay.
/// </summary>
[CreateAssetMenu(fileName = "BirdCatalog", menuName = "StormFly/Bird Catalog")]
public class BirdCatalog : ScriptableObject
{
    public List<BirdSkin> birds = new List<BirdSkin>();

    public static string GetFamilyDisplayName(BirdFamily family)
    {
        switch (family)
        {
            case BirdFamily.Starter: return "STARTER";
            case BirdFamily.Songbird: return "SONGBIRD";
            case BirdFamily.Coastal: return "COASTAL";
            case BirdFamily.Tropical: return "TROPICAL";
            case BirdFamily.Nocturnal: return "NOCTURNAL";
            case BirdFamily.Raptor: return "RAPTOR";
            default: return "BIRD";
        }
    }

    public static BirdUnlockStatus GetUnlockStatus(
        BirdSkin skin,
        Func<string, bool> isUnlocked,
        int bestScore,
        int coins,
        out string reason)
    {
        if (skin == null)
        {
            reason = "LOCKED";
            return BirdUnlockStatus.NeedsPrerequisite;
        }

        if (skin.IsStarter || (isUnlocked != null && isUnlocked(skin.skinName)))
        {
            reason = string.Empty;
            return BirdUnlockStatus.Unlocked;
        }

        if (!string.IsNullOrEmpty(skin.requiresSkinName) &&
            (isUnlocked == null || !isUnlocked(skin.requiresSkinName)))
        {
            reason = $"UNLOCK {skin.requiresSkinName.ToUpperInvariant()} FIRST";
            return BirdUnlockStatus.NeedsPrerequisite;
        }

        if (skin.requiredBestScore > 0 && bestScore < skin.requiredBestScore)
        {
            reason = $"REACH SCORE {skin.requiredBestScore:N0}";
            return BirdUnlockStatus.NeedsScore;
        }

        if (coins < skin.cost)
        {
            reason = $"NEED {skin.cost:N0} COINS";
            return BirdUnlockStatus.NeedsCoins;
        }

        reason = $"UNLOCK ({skin.cost:N0} COINS)";
        return BirdUnlockStatus.Purchasable;
    }

    public BirdSkin GetStarterBird()
    {
        if (birds == null || birds.Count == 0)
            return null;

        for (int i = 0; i < birds.Count; i++)
        {
            if (birds[i] != null && birds[i].IsStarter)
                return birds[i];
        }

        return birds[0];
    }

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

        return GetStarterBird();
    }

    /// <summary>
    /// Returns the next locked bird in progression order, or null if all are unlocked.
    /// </summary>
    public BirdSkin GetNextLockedBird()
    {
        if (birds == null || birds.Count == 0)
            return null;

        for (int i = 0; i < birds.Count; i++)
        {
            BirdSkin candidate = birds[i];
            if (candidate == null || candidate.IsStarter)
                continue;
            if (!CustomizationManager.IsSkinUnlocked(candidate.skinName))
                return candidate;
        }

        return null;
    }
}
