using UnityEngine;

namespace AccessMaze
{
    [CreateAssetMenu(menuName = "权限迷城/灰盒参数", fileName = "PrototypeSettings")]
    public sealed class PrototypeSettings : ScriptableObject
    {
        [Min(0.1f)] public float WalkSpeed = 3f;
        [Min(0.1f)] public float SneakSpeed = 1.5f;
        [Min(0.1f)] public float InteractionDistance = 1.2f;
        [Min(0.1f)] public float ReadDuration = 3f;
        [Min(0.01f)] public float DoorDuration = 0.3f;
        [Min(0.1f)] public float ViewDistance = 6f;
        [Range(1f, 179f)] public float ViewAngle = 70f;
        [Min(0.1f)] public float DetectionDuration = 1.2f;
        [Min(0.01f)] public float SenseInterval = 0.1f;
        [Min(0.1f)] public float AlarmInterval = 5f;
        [Min(0.1f)] public float LockDuration = 8f;
        [Min(0.1f)] public float GraceDuration = 4f;
    }
}
