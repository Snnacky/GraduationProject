namespace AccessMaze
{
    public sealed class NetworkRelayInteraction : InteractableTarget
    {
        public IsolationNetwork Network;
        public override bool CanInteract => Network != null && session != null && !session.Completed
            && session.Authorization != null && session.Authorization.Connected;
        public override string ActionText => Network.RelayConnected ? "切断网络中继" : "恢复网络连接";
        public override string Prompt => Network.RelayConnected ? "按 E 切断中继 · 同时失去远程设备控制" : "按 E 接通中继 · 恢复警报与控制通道";
        public override string InactivePrompt => "请先接入维护终端";
        public override InteractionMode Mode => InteractionMode.Press;
        public override void Interact(float deltaTime)
        {
            if (isActiveAndEnabled && CanInteract) Network.ToggleRelay();
        }
        public override void Cancel() { }
    }
}
