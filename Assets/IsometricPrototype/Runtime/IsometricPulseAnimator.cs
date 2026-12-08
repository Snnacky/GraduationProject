using UnityEngine;

namespace IsometricPrototype
{
    /// <summary>
    /// Loops the 4-frame 2:1 isometric red alarm signal pulse along a conduit waypoint path.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class IsometricPulseAnimator : MonoBehaviour
    {
        [SerializeField] private IsometricArtCatalog catalog;
        [SerializeField] private Vector3[] waypoints;
        [SerializeField] private float speed = 1.6f;
        [SerializeField] private float frameRate = 8f;
        [SerializeField] private bool isActive = true;

        private SpriteRenderer sr;
        private int segmentIndex;
        private float segmentT;
        private float frameTimer;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            UpdateSprite(0);
            sr.enabled = isActive;
        }

        public void SetActive(bool active)
        {
            isActive = active;
            if (sr != null)
            {
                sr.enabled = active;
            }
            if (active && waypoints != null && waypoints.Length > 0)
            {
                segmentIndex = 0;
                segmentT = 0f;
                transform.position = waypoints[0];
            }
        }

        private void Update()
        {
            if (!isActive || waypoints == null || waypoints.Length < 2)
            {
                return;
            }

            frameTimer += Time.deltaTime * frameRate;
            int frameIdx = Mathf.FloorToInt(frameTimer) % 4;
            UpdateSprite(frameIdx);

            Vector3 a = waypoints[segmentIndex];
            Vector3 b = waypoints[segmentIndex + 1];
            float dist = Mathf.Max(0.001f, Vector3.Distance(a, b));
            segmentT += (speed * Time.deltaTime) / dist;

            if (segmentT >= 1f)
            {
                segmentT = 0f;
                segmentIndex++;
                if (segmentIndex >= waypoints.Length - 1)
                {
                    segmentIndex = 0;
                }
            }

            transform.position = Vector3.Lerp(waypoints[segmentIndex], waypoints[segmentIndex + 1], segmentT);
        }

        private void UpdateSprite(int frameIdx)
        {
            if (sr == null || catalog == null || catalog.SignalPulseFrames == null || catalog.SignalPulseFrames.Length == 0)
            {
                return;
            }

            sr.sprite = catalog.SignalPulseFrames[Mathf.Clamp(frameIdx, 0, catalog.SignalPulseFrames.Length - 1)];
        }
    }
}
