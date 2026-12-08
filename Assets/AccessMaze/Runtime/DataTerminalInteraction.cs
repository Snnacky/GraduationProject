namespace AccessMaze
{
    public sealed class DataTerminalInteraction : InteractableTarget
    {
        public override bool CanInteract => session != null && !session.Completed && !session.DataRead && session.CanReadData;
        public override string ActionText => "按住读取数据";
        public override string Prompt => "按住 E 读取数据 · 松开或离开将清空进度";
        public override InteractionMode Mode => InteractionMode.Hold;
        public override float Progress01 => session == null || session.Settings == null ? 0f
            : UnityEngine.Mathf.Clamp01(session.ReadProgress / UnityEngine.Mathf.Max(0.1f, session.Settings.ReadDuration));
        public override string InactivePrompt => session == null || session.DataRead ? "" :
            session.Authorization == null || !session.Authorization.Connected ? "请先接入维护终端" : "请先切断中继，在网络隔离状态读取数据";

        public override void Interact(float deltaTime)
        {
            if (isActiveAndEnabled && CanInteract && session.Pause.IsRunning)
                session.AdvanceRead(true, deltaTime);
        }

        public override void Cancel()
        {
            if (session != null) session.CancelRead();
        }
    }
}
