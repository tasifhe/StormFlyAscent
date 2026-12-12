using Animancer;
using UnityEngine;

/// <summary>
/// Loads the player's equipped BirdSkin from BirdCatalog at scene start and swaps the 3D bird rig cleanly.
/// </summary>
public class BirdVisualLoader : MonoBehaviour
{
    [SerializeField] private BirdCatalog birdCatalog;
    [SerializeField] private Transform visualParent;

    public BirdSkin ActiveBird { get; private set; }

    private void Awake()
    {
        if (birdCatalog == null)
            return;

        string equippedName = CustomizationManager.GetEquippedSkinName();
        ActiveBird = birdCatalog.GetBirdByName(equippedName);
        if (ActiveBird != null && !CustomizationManager.IsSkinUnlocked(ActiveBird))
            ActiveBird = birdCatalog.GetStarterBird();
        if (ActiveBird == null || visualParent == null)
            return;

        if (ActiveBird.birdPrefab == null)
            return;

        Transform existingModel = null;
        for (int i = 0; i < visualParent.childCount; i++)
        {
            Transform child = visualParent.GetChild(i);
            if (child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null ||
                child.GetComponentInChildren<MeshRenderer>(true) != null)
            {
                existingModel = child;
                break;
            }
        }

        bool alreadyMatching = existingModel != null &&
                               existingModel.name.StartsWith(ActiveBird.birdPrefab.name);

        Transform activeModel = existingModel;
        BirdTrailController trailController = GetComponent<BirdTrailController>();
        if (!alreadyMatching)
        {
            trailController?.DetachToFallbackParent();

            Transform stormTrail = null;
            Transform cameraTarget = null;

            if (existingModel != null)
            {
                stormTrail = existingModel.Find("StormTrailVFX");
                cameraTarget = existingModel.Find("Camera Target");
                if (stormTrail != null) stormTrail.SetParent(visualParent, false);
                if (cameraTarget != null) cameraTarget.SetParent(visualParent, false);
                Destroy(existingModel.gameObject);
            }

            GameObject spawned = Instantiate(ActiveBird.birdPrefab, visualParent, false);
            spawned.name = ActiveBird.birdPrefab.name;
            activeModel = spawned.transform;
            activeModel.localPosition = new Vector3(0f, -0.82f, -0.06f);
            activeModel.localRotation = Quaternion.identity;

            if (stormTrail != null)
            {
                stormTrail.SetParent(activeModel, false);
                stormTrail.localPosition = new Vector3(0f, 0.2f, -0.8f);
            }
            if (cameraTarget != null)
            {
                cameraTarget.SetParent(activeModel, false);
            }
        }

        if (activeModel != null)
        {
            if (ActiveBird.modelScale > 0f)
                activeModel.localScale = Vector3.one * ActiveBird.modelScale;

            Animator anim = activeModel.GetComponentInChildren<Animator>(true);
            AnimancerComponent animancer = activeModel.GetComponent<AnimancerComponent>();
            if (animancer == null && anim != null)
            {
                animancer = activeModel.gameObject.AddComponent<AnimancerComponent>();
            }

            CharacterAnimation charAnim = GetComponent<CharacterAnimation>();
            if (charAnim != null && animancer != null)
            {
                charAnim.SetVisualRig(animancer, ActiveBird.flappingClip, ActiveBird.glideClip);
            }

            trailController?.AttachToBirdRig(activeModel);
        }
    }
}
