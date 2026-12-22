using Infrastructure.Services.GameInput;
using UnityEngine;

namespace Logic.Player
{
    public sealed class PlayerController : MonoBehaviour
    {
        public enum ControlMode
        {
            Absolute,
            Relative
        }

        [SerializeField] private ControlMode _controlMode = ControlMode.Relative;
        [SerializeField, Min(0f)] private float _relativeSensitivity = 1f;
        [SerializeField] private Vector2 _initialViewportPosition = new Vector2(0.5f, 0.65f);
        [SerializeField] private float _planeZ;
        [SerializeField] private Renderer _visual;

        private Vector2 _viewportPosition;

        public Vector3 Position => transform.position;
        internal bool HasVisual => _visual != null;

        internal void Initialize(Camera camera)
        {
            _viewportPosition = _initialViewportPosition;
            ApplyPosition(camera);
        }

        internal void Move(Camera camera, Vector3? sandboxTarget = null)
        {
            if (sandboxTarget.HasValue)
                _viewportPosition = camera.WorldToViewportPoint(sandboxTarget.Value);
            else if (InputProviderResolver.Input.TryReadMotion(out Vector2 position, out Vector2 delta))
            {
                Rect view = camera.pixelRect;
                if (view.width > 0f && view.height > 0f)
                {
                    _viewportPosition = _controlMode == ControlMode.Absolute
                        ? DivideBySize(position - view.position, view.size)
                        : _viewportPosition + DivideBySize(delta, view.size) * _relativeSensitivity;
                }
            }

            ApplyPosition(camera);
        }

        private void ApplyPosition(Camera camera)
        {
            Vector3 extents = _visual.bounds.extents;
            float height = 2f * camera.orthographicSize;
            float marginX = Mathf.Min(0.5f, extents.x / (height * camera.aspect));
            float marginY = Mathf.Min(0.5f, extents.y / height);

            _viewportPosition.x = Mathf.Clamp(_viewportPosition.x, marginX, 1f - marginX);
            _viewportPosition.y = Mathf.Clamp(_viewportPosition.y, marginY, 1f - marginY);

            float depth = _planeZ - camera.transform.position.z;
            transform.position = camera.ViewportToWorldPoint(new Vector3(_viewportPosition.x, _viewportPosition.y, depth));
        }

        private static Vector2 DivideBySize(Vector2 position, Vector2 size)
        {
            return new Vector2(position.x / size.x, position.y / size.y);
        }
    }
}
