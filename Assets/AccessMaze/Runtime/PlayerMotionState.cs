using UnityEngine;

namespace AccessMaze
{
    public readonly struct PlayerMotionState
    {
        public Vector2 InputDirection { get; }
        public bool IsMoving { get; }
        public bool IsSneaking { get; }

        public PlayerMotionState(Vector2 inputDirection, bool isMoving, bool isSneaking)
        {
            InputDirection = inputDirection;
            IsMoving = isMoving;
            IsSneaking = isSneaking;
        }
    }
}
