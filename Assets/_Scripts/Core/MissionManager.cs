using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum MissionType
{
    PassRings,
    PerfectPasses,
    CollectCoins,
    TriggerSurge,
    NearMisses,
    SmashHazards,
    ReachScore
}

[System.Serializable]
public class MissionSlot
{
    public MissionType type;
    public string title;
    public int target;
    public int progress;
    public int coinReward;
    public bool completed;
    public bool completedThisRun;
}

/// <summary>
/// Manages 3 active rotating Micro-Missions persisted across runs with mid-run toast notifications and coin rewards.
/// </summary>
public class MissionManager : MonoBehaviour
{
    public const int SlotCount = 3;

    public static MissionManager Instance { get; private set; }

    [SerializeField] private AudioClip missionCompleteSound;

    public MissionSlot[] ActiveMissions { get; } = new MissionSlot[SlotCount];
    public System.Action<MissionSlot> OnMissionCompleted;

    private bool isSubscribed;
    private int lastSessionCoins;
    private bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (SceneManager.GetActiveScene().name == SceneNames.MAIN_MENU)
            return;

        if (Instance == null)
        {
            GameObject go = new GameObject("MissionManager (Auto-Created)");
            go.AddComponent<MissionManager>();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        InitializeIfNeeded();
    }

    private void Start()
    {
        TrySubscribe();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (Instance == this)
            Instance = null;
    }

    public void InitializeIfNeeded()
    {
        if (initialized)
            return;
        initialized = true;
        LoadFromPrefs();
        PrepareMissionsForNewRun();
    }

    public void PrepareMissionsForNewRun()
    {
        lastSessionCoins = 0;
        bool dirty = false;

        for (int i = 0; i < SlotCount; i++)
        {
            if (ActiveMissions[i] == null || ActiveMissions[i].completed)
            {
                ActiveMissions[i] = GenerateMissionAvoidingDuplicates(i);
                dirty = true;
            }
            else
            {
                ActiveMissions[i].completedThisRun = false;
            }
        }

        if (dirty)
            SaveToPrefs();
    }

    private void TrySubscribe()
    {
        if (isSubscribed || ObstacleManager.Instance == null)
            return;

        ObstacleManager.Instance.OnObstacleInteraction += HandleObstacleInteraction;
        ObstacleManager.Instance.OnPerfectPass += HandlePerfectPass;
        ObstacleManager.Instance.OnCoinsChanged += HandleCoinsChanged;
        ObstacleManager.Instance.OnStormSurgeChanged += HandleStormSurgeChanged;
        ObstacleManager.Instance.OnNearMiss += HandleNearMiss;
        ObstacleManager.Instance.OnHazardSmashed += HandleHazardSmashed;
        ObstacleManager.Instance.OnScoreChanged += HandleScoreChanged;
        isSubscribed = true;
    }

    private void Unsubscribe()
    {
        if (!isSubscribed || ObstacleManager.Instance == null)
            return;

        ObstacleManager.Instance.OnObstacleInteraction -= HandleObstacleInteraction;
        ObstacleManager.Instance.OnPerfectPass -= HandlePerfectPass;
        ObstacleManager.Instance.OnCoinsChanged -= HandleCoinsChanged;
        ObstacleManager.Instance.OnStormSurgeChanged -= HandleStormSurgeChanged;
        ObstacleManager.Instance.OnNearMiss -= HandleNearMiss;
        ObstacleManager.Instance.OnHazardSmashed -= HandleHazardSmashed;
        ObstacleManager.Instance.OnScoreChanged -= HandleScoreChanged;
        isSubscribed = false;
    }

    private void HandleObstacleInteraction(ObstacleBase obs, bool success)
    {
        if (success)
            AdvanceMissions(MissionType.PassRings, 1);
    }

    private void HandlePerfectPass(ObstacleBase obs, int pts)
    {
        AdvanceMissions(MissionType.PerfectPasses, 1);
    }

    private void HandleCoinsChanged(int sessionCoins)
    {
        int delta = sessionCoins - lastSessionCoins;
        lastSessionCoins = sessionCoins;
        if (delta > 0)
            AdvanceMissions(MissionType.CollectCoins, delta);
    }

    private void HandleStormSurgeChanged(bool active)
    {
        if (active)
            AdvanceMissions(MissionType.TriggerSurge, 1);
    }

    private void HandleNearMiss(int pts)
    {
        AdvanceMissions(MissionType.NearMisses, 1);
    }

    private void HandleHazardSmashed(int pts)
    {
        AdvanceMissions(MissionType.SmashHazards, 1);
    }

    private void HandleScoreChanged(int totalScore)
    {
        SetMissionProgressMax(MissionType.ReachScore, totalScore);
    }

    public void AdvanceMissions(MissionType type, int delta)
    {
        if (delta <= 0) return;
        InitializeIfNeeded();

        bool dirty = false;
        for (int i = 0; i < SlotCount; i++)
        {
            MissionSlot slot = ActiveMissions[i];
            if (slot == null || slot.completed || slot.type != type)
                continue;

            slot.progress = Mathf.Min(slot.target, slot.progress + delta);
            dirty = true;

            if (slot.progress >= slot.target)
                CompleteSlot(slot);
        }

        if (dirty)
            SaveToPrefs();
    }

    public void SetMissionProgressMax(MissionType type, int value)
    {
        InitializeIfNeeded();

        bool dirty = false;
        for (int i = 0; i < SlotCount; i++)
        {
            MissionSlot slot = ActiveMissions[i];
            if (slot == null || slot.completed || slot.type != type)
                continue;

            if (value > slot.progress)
            {
                slot.progress = Mathf.Min(slot.target, value);
                dirty = true;

                if (slot.progress >= slot.target)
                    CompleteSlot(slot);
            }
        }

        if (dirty)
            SaveToPrefs();
    }

    private void CompleteSlot(MissionSlot slot)
    {
        if (slot.completed)
            return;

        slot.completed = true;
        slot.completedThisRun = true;

        if (slot.coinReward > 0)
            CustomizationManager.AddCoins(slot.coinReward);

        if (missionCompleteSound != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(missionCompleteSound);

        OnMissionCompleted?.Invoke(slot);
    }

    public string BuildSummaryRichText()
    {
        InitializeIfNeeded();
        StringBuilder sb = new StringBuilder(160);
        for (int i = 0; i < SlotCount; i++)
        {
            MissionSlot s = ActiveMissions[i];
            if (s == null) continue;
            if (sb.Length > 0) sb.Append('\n');

            if (s.completed)
                sb.Append($"<color=#45FF8A>DONE  {s.title}  (+{s.coinReward}c)</color>");
            else
                sb.Append($"<color=#E6EEFF>- {s.title}</color> <color=#FFD84D>({s.progress}/{s.target})</color>");
        }
        return sb.ToString();
    }

    private MissionSlot GenerateMissionAvoidingDuplicates(int slotIndex)
    {
        MissionType[] pool = (MissionType[])System.Enum.GetValues(typeof(MissionType));
        int offset = Random.Range(0, pool.Length);
        MissionType chosen = pool[(offset + slotIndex) % pool.Length];

        for (int attempt = 0; attempt < pool.Length; attempt++)
        {
            MissionType candidate = pool[(offset + attempt) % pool.Length];
            bool usedElsewhere = false;
            for (int j = 0; j < SlotCount; j++)
            {
                if (j != slotIndex && ActiveMissions[j] != null && !ActiveMissions[j].completed && ActiveMissions[j].type == candidate)
                {
                    usedElsewhere = true;
                    break;
                }
            }
            if (!usedElsewhere)
            {
                chosen = candidate;
                break;
            }
        }

        return CreateTemplate(chosen);
    }

    private static MissionSlot CreateTemplate(MissionType type)
    {
        switch (type)
        {
            case MissionType.PassRings:
                return new MissionSlot { type = type, title = "Fly through 15 Rings", target = 15, coinReward = 25 };
            case MissionType.PerfectPasses:
                return new MissionSlot { type = type, title = "Land 3 Perfect Passes", target = 3, coinReward = 35 };
            case MissionType.CollectCoins:
                return new MissionSlot { type = type, title = "Collect 25 Coins", target = 25, coinReward = 30 };
            case MissionType.TriggerSurge:
                return new MissionSlot { type = type, title = "Activate Storm Surge", target = 1, coinReward = 35 };
            case MissionType.NearMisses:
                return new MissionSlot { type = type, title = "Score 2 Near Misses", target = 2, coinReward = 40 };
            case MissionType.SmashHazards:
                return new MissionSlot { type = type, title = "Smash 2 Crystal Hazards", target = 2, coinReward = 45 };
            case MissionType.ReachScore:
            default:
                return new MissionSlot { type = MissionType.ReachScore, title = "Score 800 Points", target = 800, coinReward = 35 };
        }
    }

    private void LoadFromPrefs()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            string prefix = $"Mission_{i}_";
            if (!PlayerPrefs.HasKey(prefix + "Type"))
            {
                ActiveMissions[i] = null;
                continue;
            }

            MissionType type = (MissionType)Mathf.Clamp(PlayerPrefs.GetInt(prefix + "Type", 0), 0, 6);
            MissionSlot template = CreateTemplate(type);
            template.target = PlayerPrefs.GetInt(prefix + "Target", template.target);
            template.progress = PlayerPrefs.GetInt(prefix + "Progress", 0);
            template.coinReward = PlayerPrefs.GetInt(prefix + "Reward", template.coinReward);
            template.completed = PlayerPrefs.GetInt(prefix + "Completed", 0) == 1;
            template.completedThisRun = false;
            ActiveMissions[i] = template;
        }
    }

    public void SaveToPrefs()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            MissionSlot slot = ActiveMissions[i];
            if (slot == null) continue;
            string prefix = $"Mission_{i}_";
            PlayerPrefs.SetInt(prefix + "Type", (int)slot.type);
            PlayerPrefs.SetInt(prefix + "Target", slot.target);
            PlayerPrefs.SetInt(prefix + "Progress", slot.progress);
            PlayerPrefs.SetInt(prefix + "Reward", slot.coinReward);
            PlayerPrefs.SetInt(prefix + "Completed", slot.completed ? 1 : 0);
        }
        PlayerPrefs.Save();
    }

    public static void ClearSavedMissions()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            string prefix = $"Mission_{i}_";
            PlayerPrefs.DeleteKey(prefix + "Type");
            PlayerPrefs.DeleteKey(prefix + "Target");
            PlayerPrefs.DeleteKey(prefix + "Progress");
            PlayerPrefs.DeleteKey(prefix + "Reward");
            PlayerPrefs.DeleteKey(prefix + "Completed");
        }
        PlayerPrefs.Save();
    }
}
