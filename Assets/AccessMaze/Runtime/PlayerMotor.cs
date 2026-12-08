using System;
using UnityEngine;

namespace AccessMaze
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        private const float MovingSpeedThreshold = 0.05f;

        public PrototypeInput Input;
        public PrototypeSettings Settings;
        public TacticalPause Pause;

        private Rigidbody2D body;
        private Vector2 previousPosition;
        private bool hasPreviousPosition;

        public Rigidbody2D Body => body;
        public PlayerMotionState CurrentState { get; private set; }
        public event Action<PlayerMotionState> MotionStateChanged;

        private void Awake() => body = GetComponent<Rigidbody2D>();

        private void OnEnable() => hasPreviousPosition = false;

        private void FixedUpdate()
        {
            if (Pause.IsPaused || Time.timeScale == 0f)
            {
                body.linearVelocity = Vector2.zero;
                hasPreviousPosition = false;
                return;
            }

            Vector2 position = body.position;
            Vector2 movement = Input.Movement;
            bool sneaking = Input.Sneaking;
            float minimumDistance = MovingSpeedThreshold * Time.fixedDeltaTime;

            // 固定帧之间的真实位移包含碰撞结果，避免顶墙时仍播放行走动画。
            bool isMoving = hasPreviousPosition
                && movement.sqrMagnitude > 0f
                && (position - previousPosition).sqrMagnitude > minimumDistance * minimumDistance;
            previousPosition = position;
            hasPreviousPosition = true;

            float speed = sneaking ? Settings.SneakSpeed : Settings.WalkSpeed;
            body.linearVelocity = movement * speed;
            PublishState(movement, isMoving, sneaking);
        }

        private void PublishState(Vector2 inputDirection, bool isMoving, bool isSneaking)
        {
            if (CurrentState.InputDirection.Equals(inputDirection)
                && CurrentState.IsMoving == isMoving
                && CurrentState.IsSneaking == isSneaking)
                return;

            CurrentState = new PlayerMotionState(inputDirection, isMoving, isSneaking);
            MotionStateChanged?.Invoke(CurrentState);
        }

        private void OnDisable()
        {
            if (body != null) body.linearVelocity = Vector2.zero;
            hasPreviousPosition = false;

            if (Application.isPlaying && Time.timeScale > 0f && (Pause == null || !Pause.IsPaused))
                PublishState(Vector2.zero, false, CurrentState.IsSneaking);
        }
    }
}
