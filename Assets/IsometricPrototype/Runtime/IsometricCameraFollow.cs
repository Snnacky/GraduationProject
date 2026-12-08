using UnityEngine;

namespace IsometricPrototype
{
    /// <summary>
    /// Smoothly follows a target on the XY plane while preserving the orthographic camera Z offset.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IsometricCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float smoothTime = 0.14f;
        [SerializeField] private Vector3 offset = new Vector3(0f, 0.25f, -10f);

        private Vector3 velocity;

        public void SetTarget(Transform followTarget)
        {
            target = followTarget;
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            Vector3 desired = new Vector3(
                target.position.x + offset.x,
                target.position.y + offset.y,
                offset.z);

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
        }
    }
}
