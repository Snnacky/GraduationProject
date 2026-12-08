using UnityEngine;

namespace AccessMaze
{
    [CreateAssetMenu(menuName = "权限迷城/隔离作业参数", fileName = "IsolationSettings")]
    public sealed class IsolationSettings : ScriptableObject
    {
        [Min(1)] public int TokenCapacity = 2;
        [Min(0.01f)] public float HopDuration = 0.75f;
        [Min(0.01f)] public float AlarmLifetime = 6f;
        [Min(0.01f)] public float AlarmFlashDuration = 0.6f;
    }
}
