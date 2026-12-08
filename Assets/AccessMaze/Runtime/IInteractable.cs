namespace AccessMaze
{
    public enum InteractionMode { Press, Hold }

    public interface IInteractable
    {
        bool CanInteract { get; }
        string ActionText { get; }
        string Prompt { get; }
        InteractionMode Mode { get; }
        float Progress01 { get; }
        void Interact(float deltaTime);
        void Cancel();
    }
}
