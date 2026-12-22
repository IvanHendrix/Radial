using UnityEngine;

namespace Logic
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Vector3 _offset = new Vector3(0f, 1.8f, -10f);

        public Camera View { get; private set; }

        internal void Initialize()
        {
            View = GetComponent<Camera>();
        }

        internal void Follow(Vector3 targetPosition)
        {
            transform.position = targetPosition + _offset;
        }
    }
}
