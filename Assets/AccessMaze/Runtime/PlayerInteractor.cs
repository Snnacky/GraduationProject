using System;
using System.Collections.Generic;
using UnityEngine;

namespace AccessMaze
{
    public sealed class PlayerInteractor : MonoBehaviour
    {
        // 平方距离容差覆盖刚体插值的浮点抖动，避免等距时来回切换。
        private const float DistanceTieTolerance = 0.0001f;
        public PrototypeSession Session;
        public PrototypeInput Input;
        public PrototypeSettings Settings;
        // 保留旧场景引用，仅供编辑器接入器迁移目标列表。
        [HideInInspector] public Transform MaintenanceTerminal;
        [HideInInspector] public Transform DataTerminal;
        [SerializeField] private InteractableTarget[] targets = Array.Empty<InteractableTarget>();

        public IReadOnlyList<InteractableTarget> Targets => targets;
        public InteractableTarget CurrentTarget { get; private set; }
        public string Prompt { get; private set; } = "";
        public bool IsPromptVisible { get; private set; }
        public bool IsHeld { get; private set; }
        public event Action InteractionChanged;

        private readonly RaycastHit2D[] hits = new RaycastHit2D[4];
        private ContactFilter2D wallFilter;
        private InteractableTarget activeHold;

        private void Awake() => wallFilter = new ContactFilter2D
            { useLayerMask = true, layerMask = 1 << 9, useTriggers = false };

        private void OnEnable()
        {
            if (Session == null || Session.Pause == null) return;
            Session.Changed += OnSessionChanged;
            Session.Pause.RunningChanged += OnRunningChanged;
        }

        public void ConfigureTargets(InteractableTarget[] candidates)
        {
            CancelHold();
            targets = candidates ?? Array.Empty<InteractableTarget>();
            CurrentTarget = null;
        }

        private void Update()
        {
            if (Session == null || Settings == null || Input == null) return;
            if (!Session.Pause.IsRunning) return;
            RefreshSelection(Input.InteractHeld);
            InteractableTarget target = CurrentTarget;
            if (target == null) return;

            if (target.Mode == InteractionMode.Hold)
            {
                if (Input.InteractHeld)
                {
                    activeHold = target;
                    target.Interact(Time.deltaTime);
                }
                else CancelHold();
            }
            else if (Input.InteractPressed) target.Interact(0f);

            // 完成操作的当帧撤下提示，不等待下一帧的筛选。
            if (!target.CanInteract) RefreshSelection(Input.InteractHeld);
        }

        private void RefreshSelection(bool held)
        {
            InteractableTarget next = null;
            float bestDistance = float.PositiveInfinity;
            string idlePrompt = "";
            for (int i = 0; i < targets.Length; i++)
            {
                InteractableTarget candidate = targets[i];
                if (candidate == null || !candidate.isActiveAndEnabled
                    || !WithinReach(candidate.transform, out float distance)) continue;
                if (!candidate.CanInteract)
                {
                    if (idlePrompt.Length == 0) idlePrompt = candidate.InactivePrompt;
                    continue;
                }
                bool tie = Mathf.Abs(distance - bestDistance) <= DistanceTieTolerance;
                if (next == null || (!tie && distance < bestDistance)
                    || (tie && candidate == CurrentTarget))
                {
                    next = candidate;
                    bestDistance = distance;
                }
            }
            if (next != CurrentTarget) CancelHold();
            Publish(next, next != null, held && next != null, next != null ? next.Prompt : idlePrompt);
        }

        private bool WithinReach(Transform target, out float squaredDistance)
        {
            Vector2 offset = target.position - transform.position;
            squaredDistance = offset.sqrMagnitude;
            if (squaredDistance > Settings.InteractionDistance * Settings.InteractionDistance) return false;
            if (squaredDistance < 0.000001f) return true;
            float distance = Mathf.Sqrt(squaredDistance);
            return Physics2D.Raycast(transform.position, offset / distance, wallFilter, hits, distance) == 0;
        }

        private void Publish(InteractableTarget target, bool visible, bool held, string prompt)
        {
            if (CurrentTarget == target && IsPromptVisible == visible && IsHeld == held && Prompt == prompt) return;
            CurrentTarget = target;
            IsPromptVisible = visible;
            IsHeld = held;
            Prompt = prompt;
            InteractionChanged?.Invoke();
        }

        private void CancelHold()
        {
            InteractableTarget previous = activeHold;
            activeHold = null;
            if (previous != null) previous.Cancel();
        }

        private void OnRunningChanged(bool running)
        {
            if (!running) Publish(CurrentTarget, false, false, "");
        }

        private void OnSessionChanged()
        {
            if (Session.Ended)
            {
                CancelHold();
                Publish(null, false, false, "");
            }
            else if (Session.Pause.IsRunning && Settings != null) RefreshSelection(IsHeld);
        }

        private void OnDisable()
        {
            if (Session != null)
            {
                Session.Changed -= OnSessionChanged;
                if (Session.Pause != null) Session.Pause.RunningChanged -= OnRunningChanged;
            }
            CancelHold();
            Publish(null, false, false, "");
        }
    }
}
