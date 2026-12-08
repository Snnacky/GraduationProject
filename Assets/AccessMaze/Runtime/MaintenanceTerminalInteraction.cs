namespace AccessMaze
{
    public sealed class MaintenanceTerminalInteraction : InteractableTarget
    {
        public override bool CanInteract => session != null && session.Authorization != null
            && !session.Completed && !session.Authorization.Connected;
        public override string ActionText => "接入维护网络";
        public override string Prompt => "按 E 接入维护网络";
        public override InteractionMode Mode => InteractionMode.Press;
        public override string InactivePrompt => session != null && session.Authorization != null
            && session.Authorization.Connected ? "已接入维护网络 · Tab 管理授权" : "";

        public override void Interact(float deltaTime)
        {
            if (isActiveAndEnabled && CanInteract && session.Pause.IsRunning) session.Connect();
        }

        public override void Cancel() { }
    }
}
