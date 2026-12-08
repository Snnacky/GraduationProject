using UnityEngine;
using UnityEngine.InputSystem;

namespace AccessMaze
{
    public sealed class PrototypeInput : MonoBehaviour
    {
        private InputAction move;
        private InputAction interact;
        private InputAction sneak;
        private InputAction tactical;

        public Vector2 Movement => Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        public bool InteractPressed => interact.WasPressedThisFrame();
        public bool InteractHeld => interact.IsPressed();
        public bool Sneaking => sneak.IsPressed();
        public bool TacticalPressed => tactical.WasPressedThisFrame();

        private void Awake()
        {
            move = new InputAction("移动", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            interact = new InputAction("交互", InputActionType.Button, "<Keyboard>/e");
            sneak = new InputAction("潜行", InputActionType.Button, "<Keyboard>/leftShift");
            tactical = new InputAction("战术视图", InputActionType.Button, "<Keyboard>/tab");
            move.Enable();
            interact.Enable();
            sneak.Enable();
            tactical.Enable();
        }

        private void OnDestroy()
        {
            move?.Dispose();
            interact?.Dispose();
            sneak?.Dispose();
            tactical?.Dispose();
        }
    }
}
