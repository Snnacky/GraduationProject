using System;
using UnityEngine;

namespace AccessMaze
{
    public sealed class TacticalPause : MonoBehaviour
    {
        public PrototypeInput Input;
        public bool IsPaused { get; private set; }
        public bool IsRunning => !IsPaused && !finished;
        public event Action<bool> Changed;
        public event Action<bool> RunningChanged;
        private bool finished;

        private void Update()
        {
            if (!finished && Input.TacticalPressed)
                SetPaused(!IsPaused);
        }

        public void SetPaused(bool paused)
        {
            if (finished || IsPaused == paused) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            RunningChanged?.Invoke(!paused);
            Changed?.Invoke(paused);
        }

        public void Finish()
        {
            SetPaused(false);
            finished = true;
            Time.timeScale = 0f;
            RunningChanged?.Invoke(false);
        }

        private void OnDestroy() => Time.timeScale = 1f;
    }
}
