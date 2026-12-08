using UnityEngine;

namespace AccessMaze
{
    public enum PlayerFacing
    {
        Down = 0,
        Left = 1,
        Right = 2,
        Up = 3,
        DownLeft = 4,
        DownRight = 5,
        UpLeft = 6,
        UpRight = 7
    }

    public sealed class PlayerAnimationPresenter : MonoBehaviour
    {
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int IsSneakingHash = Animator.StringToHash("IsSneaking");
        private static readonly int FacingHash = Animator.StringToHash("Facing");

        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Animator animator;

        private PlayerMotor subscribedMotor;
        private TacticalPause subscribedPause;
        private PlayerFacing facing = PlayerFacing.Down;

        public void Configure(PlayerMotor source, Animator target)
        {
            Unsubscribe();
            motor = source;
            animator = target;

            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable() => Subscribe();

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            // AddComponent 会先触发 OnEnable，允许构建器随后再注入依赖。
            if (!Application.isPlaying || !isActiveAndEnabled
                || motor == null || animator == null || subscribedMotor != null)
                return;

            subscribedMotor = motor;
            subscribedMotor.MotionStateChanged += Present;
            subscribedPause = subscribedMotor.Pause;
            if (subscribedPause != null) subscribedPause.RunningChanged += SetRunning;
            SetRunning(subscribedPause == null || subscribedPause.IsRunning);
            Present(subscribedMotor.CurrentState);
        }

        private void Unsubscribe()
        {
            if (subscribedMotor != null) subscribedMotor.MotionStateChanged -= Present;
            if (subscribedPause != null) subscribedPause.RunningChanged -= SetRunning;
            subscribedMotor = null;
            subscribedPause = null;
        }

        private void SetRunning(bool isRunning)
        {
            // timeScale 变为零的当帧仍可能持有 deltaTime，必须立即停止动画推进。
            if (animator != null) animator.speed = isRunning ? 1f : 0f;
        }

        private void Present(PlayerMotionState state)
        {
            if (animator == null) return;

            facing = ResolveFacing(state.InputDirection, facing);
            animator.SetBool(IsMovingHash, state.IsMoving);
            animator.SetBool(IsSneakingHash, state.IsSneaking);
            animator.SetInteger(FacingHash, (int)facing);
        }

        public static PlayerFacing ResolveFacing(Vector2 input, PlayerFacing current)
        {
            bool hasHorizontal = input.x != 0f;
            bool hasVertical = input.y != 0f;
            if (!hasHorizontal && !hasVertical) return current;

            if (hasHorizontal && hasVertical)
            {
                if (input.y < 0f)
                    return input.x < 0f ? PlayerFacing.DownLeft : PlayerFacing.DownRight;
                return input.x < 0f ? PlayerFacing.UpLeft : PlayerFacing.UpRight;
            }

            if (hasHorizontal) return input.x < 0f ? PlayerFacing.Left : PlayerFacing.Right;
            return input.y < 0f ? PlayerFacing.Down : PlayerFacing.Up;
        }
    }
}
