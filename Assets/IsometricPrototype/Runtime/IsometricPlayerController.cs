using UnityEngine;
using UnityEngine.InputSystem;

namespace IsometricPrototype
{
    /// <summary>
    /// 2:1 isometric 2.5D character controller supporting 8-direction Animator playback
    /// with automatic SpriteRenderer.flipX fallback for single-sprite placeholders.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public sealed class IsometricPlayerController : MonoBehaviour
    {
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int IsSneakingHash = Animator.StringToHash("IsSneaking");
        private static readonly int FacingHash = Animator.StringToHash("Facing");

        private const int FacingDown = 0;
        private const int FacingLeft = 1;
        private const int FacingRight = 2;
        private const int FacingUp = 3;
        private const int FacingDownLeft = 4;
        private const int FacingDownRight = 5;
        private const int FacingUpLeft = 6;
        private const int FacingUpRight = 7;

        [Header("Movement (2:1 Isometric)")]
        [SerializeField] private float moveSpeed = 3.5f;
        [SerializeField, Range(0.1f, 1f)] private float sneakMultiplier = 0.5f;

        [Header("Visual References")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;

        private Rigidbody2D body;
        private Vector2 rawInput;
        private bool isSneaking;
        private int lastFacing = FacingDown;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }
        }

        private void Update()
        {
            ReadInput();
            UpdateVisualDirection();
        }

        private void FixedUpdate()
        {
            if (rawInput.sqrMagnitude > 1e-4f)
            {
                // Normalize screen-space input first so diagonal movement doesn't speed up,
                // then compress Y by 0.5 to match true 2:1 isometric ground-plane speed.
                Vector2 dir = rawInput.normalized;
                float speed = moveSpeed * (isSneaking ? sneakMultiplier : 1f);
                body.linearVelocity = new Vector2(dir.x, dir.y * 0.5f) * speed;
            }
            else
            {
                body.linearVelocity = Vector2.zero;
            }
        }

        private void OnDisable()
        {
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }
        }

        private void ReadInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                float x = 0f;
                float y = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;

                rawInput = new Vector2(x, y);
                isSneaking = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                return;
            }

            rawInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            isSneaking = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        private void UpdateVisualDirection()
        {
            bool isMoving = rawInput.sqrMagnitude > 1e-4f;

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                if (isMoving)
                {
                    lastFacing = ResolveFacing(rawInput);
                }

                animator.SetBool(IsMovingHash, isMoving);
                animator.SetBool(IsSneakingHash, isSneaking);
                animator.SetInteger(FacingHash, lastFacing);

                if (spriteRenderer != null && spriteRenderer.flipX)
                {
                    spriteRenderer.flipX = false;
                }
            }
            else if (spriteRenderer != null)
            {
                if (rawInput.x < -0.01f)
                {
                    spriteRenderer.flipX = true;
                }
                else if (rawInput.x > 0.01f)
                {
                    spriteRenderer.flipX = false;
                }
            }
        }

        private static int ResolveFacing(Vector2 input)
        {
            bool hasX = Mathf.Abs(input.x) > 0.01f;
            bool hasY = Mathf.Abs(input.y) > 0.01f;

            if (hasX && hasY)
            {
                if (input.y < 0f)
                {
                    return input.x < 0f ? FacingDownLeft : FacingDownRight;
                }
                return input.x < 0f ? FacingUpLeft : FacingUpRight;
            }

            if (hasX)
            {
                return input.x < 0f ? FacingLeft : FacingRight;
            }

            return input.y < 0f ? FacingDown : FacingUp;
        }
    }
}
