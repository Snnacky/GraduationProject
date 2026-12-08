using UnityEngine;

namespace AccessMaze
{
    public abstract class InteractableTarget : MonoBehaviour, IInteractable
    {
        [SerializeField] protected PrototypeSession session;
        public abstract bool CanInteract { get; }
        public abstract string ActionText { get; }
        public abstract string Prompt { get; }
        public abstract InteractionMode Mode { get; }
        public virtual float Progress01 => 0f;
        public virtual string InactivePrompt => "";
        public void Configure(PrototypeSession owner) => session = owner;
        public abstract void Interact(float deltaTime);
        public abstract void Cancel();
        protected virtual void OnDisable() => Cancel();
    }
}
