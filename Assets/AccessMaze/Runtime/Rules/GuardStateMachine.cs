using System;

namespace AccessMaze
{
    public enum GuardState { Patrol, Investigating, Chasing, Searching, Returning, Captured }

    public sealed class GuardStateMachine
    {
        public GuardState State { get; private set; }
        public event Action<GuardState> Changed;
        private readonly float confirmation;
        private readonly float capture;
        private readonly float search;
        private float sightTime;
        private float captureTime;
        private float searchTime;

        public GuardStateMachine(float confirmation, float capture, float search)
        {
            if (confirmation <= 0f || capture <= 0f || search <= 0f
                || float.IsNaN(confirmation + capture + search) || float.IsInfinity(confirmation + capture + search))
                throw new ArgumentOutOfRangeException(nameof(confirmation));
            this.confirmation = confirmation;
            this.capture = capture;
            this.search = search;
        }

        public bool ReportAlarm()
        {
            if (State == GuardState.Chasing || State == GuardState.Captured) return false;
            searchTime = 0f;
            Transition(GuardState.Investigating);
            return true;
        }

        public void Tick(float deltaTime, bool visible, bool withinCaptureRange, bool arrived)
        {
            if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (deltaTime == 0f || State == GuardState.Captured) return;
            sightTime = visible ? sightTime + deltaTime : 0f;
            if (visible && sightTime >= confirmation) Transition(GuardState.Chasing);
            if (State == GuardState.Chasing)
            {
                captureTime = visible && withinCaptureRange ? captureTime + deltaTime : 0f;
                if (captureTime >= capture) Transition(GuardState.Captured);
                else if (!visible) Transition(GuardState.Searching);
            }
            else if (State == GuardState.Investigating && arrived) Transition(GuardState.Searching);
            else if (State == GuardState.Searching && arrived)
            {
                searchTime += deltaTime;
                if (searchTime >= search) Transition(GuardState.Returning);
            }
            else if (State == GuardState.Returning && arrived) Transition(GuardState.Patrol);
        }

        private void Transition(GuardState next)
        {
            if (State == next) return;
            State = next;
            captureTime = 0f;
            searchTime = 0f;
            Changed?.Invoke(next);
        }
    }
}
