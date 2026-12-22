using UnityEngine;

namespace Logic.Level.Fragments
{
    [RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    public sealed class FragmentView : MonoBehaviour
    {
        [SerializeField] private Collider _attachedSupport;
        [SerializeField] private Vector4 _circleMask;
        [Tooltip("Optional local bounds source for gameplay when the rendered mesh adds visual depth.")]
        [SerializeField] private Mesh _gameplayMesh;

        private static readonly int OpacityId = Shader.PropertyToID("_FragmentOpacity");
        private static readonly int CircleMaskId = Shader.PropertyToID("_FragmentCircle");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ReleasedId = Shader.PropertyToID("_Released");
        private bool _released;
        private static MaterialPropertyBlock _properties;

        private MeshRenderer _renderer;
        private Vector3 _initialScale;
        private Vector3 _displayScale;
        private float _opacity = 1f;

        internal Mesh GameplayMesh => _gameplayMesh != null ? _gameplayMesh : GetComponent<MeshFilter>().sharedMesh;

        internal void Initialize()
        {
            _renderer = GetComponent<MeshRenderer>();
            _initialScale = transform.localScale;
            _displayScale = _initialScale;
            if (_circleMask.z > 0f)
                ApplyOpacity(1f);
        }

        internal void SetVisible(bool visible)
        {
            if (_renderer != null)
                _renderer.enabled = visible;
        }

        internal void SetSupportEnabled(bool enabled)
        {
            if (_attachedSupport != null)
                _attachedSupport.enabled = enabled;
        }

        internal void Attach(Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            transform.SetParent(parent, false);
            transform.SetLocalPositionAndRotation(localPosition, localRotation);
            _displayScale = _initialScale;
            transform.localScale = _initialScale;
            _renderer.enabled = true;
            if (_opacity != 1f || _released)
            {
                _released = false;
                ApplyOpacity(1f);
            }
            if (_attachedSupport != null)
                _attachedSupport.enabled = true;
        }

        internal void Detach(Transform simulationRoot)
        {
            if (_attachedSupport != null)
                _attachedSupport.enabled = false;

            transform.SetParent(simulationRoot, true);
            _displayScale = transform.localScale;
            if (_gameplayMesh != null && _renderer.sharedMaterial.HasProperty(ReleasedId))
            {
                _released = true;
                ApplyOpacity(_opacity);
            }
        }

        internal void Present(Vector3 position, Quaternion rotation, float scale, bool visible, float opacity)
        {
            _renderer.enabled = visible;
            if (!visible)
                return;

            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = _displayScale * scale;
            if (_opacity != opacity)
                ApplyOpacity(opacity);
        }

        private void ApplyOpacity(float opacity)
        {
            _opacity = opacity;
            _properties ??= new MaterialPropertyBlock();
            _properties.Clear();
            // URP Lit reads opacity from the base color instead of _FragmentOpacity.
            if (_gameplayMesh != null && _renderer.sharedMaterial.HasProperty(BaseColorId))
            {
                Color color = _renderer.sharedMaterial.GetColor(BaseColorId);
                color.a *= opacity;
                _properties.SetColor(BaseColorId, color);
            }
            _properties.SetVector(CircleMaskId, _circleMask);
            _properties.SetFloat(OpacityId, opacity);
            if (_released)
                _properties.SetFloat(ReleasedId, 1f);
            // Unity copies these values into the renderer, so all views can reuse one transfer block.
            _renderer.SetPropertyBlock(_properties);
        }
    }
}
