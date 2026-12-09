using UnityEngine;
using UnityEngine.InputSystem;

namespace IsometricPrototype
{
    /// <summary>
    /// 2:1 等距视角三层独立 Y 排序科幻双扇滑门控制器：
    /// Layer0_BackFrame（远侧门柱与门槛）、Layer1_SlidingPanels（滑门门板与顶部过梁）、Layer2_FrontJamb（近侧门柱与读卡器）。
    /// 三层各自保持 sortingOrder=0 与 SpriteSortPoint.Pivot，按实际接地点参与场景实时前后遮挡；
    /// 运行时靠近门按 E 可在开启与关闭间手动切换（受 allowManualToggle 与锁定态约束）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IsometricDoorShowcase : MonoBehaviour
    {
        public const int StateClosed = 0;
        public const int StateHalfOpen = 1;
        public const int StateOpen = 2;
        public const int StateLocked = 3;

        [Header("Door Configuration")]
        [SerializeField] private IsometricArtCatalog catalog;
        [SerializeField] private bool isNeswAxis;
        [SerializeField, Range(0, 3)] private int state = StateOpen;
        [SerializeField] private float interactRadius = 1.15f;
        [SerializeField] private bool allowManualToggle = true;

        [Header("Layer References")]
        [SerializeField] private SpriteRenderer backFrameRenderer;
        [SerializeField] private SpriteRenderer panelsRenderer;
        [SerializeField] private SpriteRenderer frontJambRenderer;
        [SerializeField] private Collider2D blockingCollider;
        [SerializeField] private Transform playerTransform;

        public int CurrentState => state;

        private void Awake()
        {
            ApplyVisuals();
        }

        private void Update()
        {
            if (!allowManualToggle || playerTransform == null)
            {
                return;
            }

            if (WasInteractPressed() && Vector2.Distance(playerTransform.position, transform.position) <= interactRadius)
            {
                if (state == StateLocked)
                {
                    return;
                }
                SetState(state == StateOpen ? StateClosed : StateOpen);
            }
        }

        public void SetState(int newState)
        {
            state = Mathf.Clamp(newState, StateClosed, StateLocked);
            ApplyVisuals();
        }

        public void SetManualToggleEnabled(bool enabled)
        {
            allowManualToggle = enabled;
        }

        public void ApplyVisuals()
        {
            if (catalog == null)
            {
                return;
            }

            Sprite[] layers = isNeswAxis ? catalog.DoorNeswLayers : catalog.DoorNwseLayers;
            if (layers == null || layers.Length < 12)
            {
                return;
            }

            int clamped = Mathf.Clamp(state, 0, 3);
            if (backFrameRenderer != null)
            {
                backFrameRenderer.sprite = layers[clamped];
            }
            if (panelsRenderer != null)
            {
                panelsRenderer.sprite = layers[4 + clamped];
            }
            if (frontJambRenderer != null)
            {
                frontJambRenderer.sprite = layers[8 + clamped];
            }
            if (blockingCollider != null)
            {
                blockingCollider.enabled = (clamped != StateOpen);
            }
        }

        private static bool WasInteractPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                return kb.eKey.wasPressedThisFrame;
            }
            return Input.GetKeyDown(KeyCode.E);
        }
    }
}
