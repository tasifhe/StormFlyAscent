using UnityEngine;

namespace EpicToonFX
{
    public class ETFXLightFade : MonoBehaviour
    {
        [Header("Seconds to dim the light")]
        public float life = 0.2f;
        public bool killAfterLife = true;

        private Light li;
        private float initIntensity;
        private bool hasFaded;

        void Awake()
        {
            li = GetComponent<Light>();
            if (li != null)
            {
                initIntensity = li.intensity;
            }
        }

        void OnEnable()
        {
            if (li != null)
            {
                hasFaded = false;
                li.intensity = initIntensity;
                li.enabled = true;
            }
        }

        void Update()
        {
            if (hasFaded || li == null)
            {
                return;
            }

            float duration = Mathf.Max(0.0001f, life);
            li.intensity -= initIntensity * (Time.deltaTime / duration);

            if (li.intensity <= 0f)
            {
                li.intensity = 0f;
                hasFaded = true;
                if (killAfterLife)
                {
                    li.enabled = false;
                }
            }
        }
    }
}