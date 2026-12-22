using UnityEngine;

namespace Logic.Player
{
    // One active Main camera and well. Limit the shader trail to relative steering.
    public sealed class VortexVisual : MonoBehaviour
    {
        private static readonly int Hole = Shader.PropertyToID("_RadialHole");
        [SerializeField] private Transform _camera;
        private Vector2 _previous;
        private Vector2 _drift;

        private void OnEnable()
        {
            _previous = transform.position - _camera.position;
            _drift = Vector2.zero;
        }

        private void LateUpdate()
        {
            Vector3 p = transform.position;
            Vector2 anchor = p - _camera.position;
            Vector2 delta = anchor - _previous;
            _previous = anchor;
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                Vector2 target = Vector2.ClampMagnitude(delta / (dt * 6f), 1f);
                _drift = delta.sqrMagnitude > 1f ? Vector2.zero : Vector2.Lerp(_drift, target, 1f - Mathf.Exp(-13f * dt));
            }
            Shader.SetGlobalVector(Hole, new Vector4(p.x, p.y, _drift.x, _drift.y));
        }

        private void OnDisable() => Shader.SetGlobalVector(Hole, Vector4.zero);
    }
}
