using Logic.Level.InteractableObjects;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Logic.Level.Fragments
{
    [DefaultExecutionOrder(-10)]
    public sealed class FragmentSandbox : MonoBehaviour
    {
        private const int ComparisonLayout = 1;
        private const int WallLayout = 3;
        private const int DiscLayout = 4;
        private const int SolidDemoLayout = 5;
        private const int DynamicDemoLayout = 6;
        private const int VolumeWallLayout = 7;
        private const float PassStartY = -2.1f;
        private const float PassEndY = 2.1f;
        private const float ReversalY = 0.4f;

        [SerializeField] private FragmentSimulation _simulation;
        [SerializeField] private FragmentView _fragmentPrefab;
        [SerializeField, Min(1)] private int _columns = 20;
        [SerializeField, Min(1)] private int _rows = 18;
        [SerializeField, Min(0.01f)] private float _spacing = 0.22f;
        [SerializeField] private Key _resetKey = Key.R;
        [SerializeField] private Obstacle[] _resolutionVariants;
        [SerializeField] private GameplayTuning _referenceTuning;
        [SerializeField] private GameplayTuning _strongSuctionTuning;
        [SerializeField] private GameplayTuning _v3Tuning;
        [SerializeField] private GameplayTuning _v31Tuning;
        [SerializeField] private Obstacle _v3Wall;
        [SerializeField] private Obstacle _volumeWall;
        [SerializeField] private Obstacle _v3Disc;
        [SerializeField] private GameObject _solidDemo;
        [SerializeField] private GameObject _dynamicDemo;

        [System.Serializable]
        private struct WallLook
        {
            public Material Surface;
            public Material Sky;
            public Vector3 LightAngles;
            public Color LightColor;
            public float Intensity;
        }

        [SerializeField] private WallLook[] _looks;
        [SerializeField] private Light _keyLight;
        [SerializeField] private Renderer _backdrop;
        private int _look;
        private Renderer[] _wallRenderers;
        private bool _hideStats;

        private Transform _layout;
        private int _layoutIndex;
        private GameplayTuning _selectedTuning;
        private bool _movingPanel;
        private float _passSpeed;
        private float _passDistance;
        private bool _reversePass;
        private bool _passFinished;
        private readonly int[] _stateCounts = new int[4];

#if UNITY_EDITOR
        // A script reload restores the instantiated layout, but loses the registration lists,
        // controller singletons and input bindings. Restart only this standalone preview.
        [UnityEditor.Callbacks.DidReloadScripts]
        private static void RestorePreviewAfterReload()
        {
            if (!UnityEditor.EditorApplication.isPlaying || GameController.Instance != null ||
                UnityEngine.SceneManagement.SceneManager.sceneCount != 1)
                return;

            var sandbox = FindFirstObjectByType<FragmentSandbox>();
            if (sandbox == null || sandbox._layout == null || sandbox.gameObject.scene.path != "Assets/Scenes/FragmentSandbox.unity")
                return;

            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(sandbox.gameObject.scene.path,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        }
#endif

        private void Start()
        {
            if (GameController.Instance == null || _simulation == null || _fragmentPrefab == null)
            {
                Debug.LogError("FragmentSandbox requires a GameController, fragment simulation, and fragment prefab.", this);
                enabled = false;
                return;
            }

            _selectedTuning = _v31Tuning != null ? _v31Tuning : _v3Tuning;
            LoadLayout(_volumeWall != null ? VolumeWallLayout : _v3Wall != null ? WallLayout : ComparisonLayout);
        }

        private void LoadLayout(int variant) => LoadLayoutAt(variant, null);

        private void LoadLayoutAt(int variant, Vector3? startTarget)
        {
            GameObject prefab = null;
            if (variant == WallLayout)
                prefab = _v3Wall != null ? _v3Wall.gameObject : null;
            else if (variant == VolumeWallLayout)
                prefab = _volumeWall != null ? _volumeWall.gameObject : null;
            else if (variant == DiscLayout)
                prefab = _v3Disc != null ? _v3Disc.gameObject : null;
            else if (variant == SolidDemoLayout)
                prefab = _solidDemo;
            else if (variant == DynamicDemoLayout)
                prefab = _dynamicDemo;
            else if (variant >= 0 && _resolutionVariants != null && variant < _resolutionVariants.Length &&
                     _resolutionVariants[variant] != null)
                prefab = _resolutionVariants[variant].gameObject;

            if (variant >= 0 && prefab == null)
                return;

            CancelPass();
            if (_layout != null)
            {
                _layout.gameObject.SetActive(false);
                Destroy(_layout.gameObject);
            }

            _layoutIndex = variant;
            _movingPanel &= variant == ComparisonLayout;
            _layout = new GameObject(prefab != null ? prefab.name : "Loose Fragments").transform;
            _layout.SetParent(transform, false);
            if (prefab != null)
                Instantiate(prefab, _layout, false);

            _wallRenderers = variant == VolumeWallLayout ? _layout.GetComponentsInChildren<Renderer>(true) : null;
            ApplyLook(_look);

            GameController.Instance.SetSandboxObstacles(_layout, _movingPanel || RebuildsOnReset(variant));
            GameController.Instance.ResetAbsorption(_selectedTuning, startTarget);
            if (prefab != null)
                return;

            for (int row = 0; row < _rows; row++)
            {
                for (int column = 0; column < _columns; column++)
                {
                    Vector3 localPosition = new Vector3(column - (_columns - 1) * 0.5f, row - (_rows - 1) * 0.5f, 0f) * _spacing;
                    FragmentView view = Instantiate(_fragmentPrefab, _layout.TransformPoint(localPosition), _layout.rotation, _layout);
                    _simulation.Register(view, detachedRoot: _layout);
                }
            }
        }

        private void ApplyLook(int index)
        {
            if (_looks == null || index >= _looks.Length || !_backdrop || !_keyLight)
                return;
            _look = index;
            _backdrop.enabled = _wallRenderers != null;
            if (_wallRenderers == null)
            {
                _keyLight.transform.rotation = Quaternion.Euler(36, -32, 0);
                _keyLight.color = Color.white;
                _keyLight.intensity = 1.55f;
                return;
            }

            WallLook look = _looks[index];
            _backdrop.sharedMaterial = look.Sky;
            _keyLight.transform.rotation = Quaternion.Euler(look.LightAngles);
            _keyLight.color = look.LightColor;
            _keyLight.intensity = look.Intensity;
            foreach (var surface in _wallRenderers)
                surface.sharedMaterial = look.Surface;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.tabKey.wasPressedThisFrame)
                    _hideStats = !_hideStats;
                if (keyboard.f1Key.wasPressedThisFrame)
                    ApplyLook(0);
                else if (keyboard.f2Key.wasPressedThisFrame)
                    ApplyLook(1);
                else if (keyboard.f3Key.wasPressedThisFrame)
                    ApplyLook(2);
                else if (keyboard.digit0Key.wasPressedThisFrame)
                    LoadLayout(-1);
                else if (keyboard.digit1Key.wasPressedThisFrame)
                    LoadLayout(0);
                else if (keyboard.digit2Key.wasPressedThisFrame)
                    LoadLayout(ComparisonLayout);
                else if (keyboard.digit3Key.wasPressedThisFrame)
                    LoadLayout(2);
                else if (keyboard.digit4Key.wasPressedThisFrame)
                    SelectTuning(null);
                else if (keyboard.digit5Key.wasPressedThisFrame && _referenceTuning != null)
                    SelectTuning(_referenceTuning);
                else if (keyboard.digit6Key.wasPressedThisFrame && _strongSuctionTuning != null)
                    SelectTuning(_strongSuctionTuning);
                else if (keyboard.digit7Key.wasPressedThisFrame && _v3Tuning != null)
                    SelectTuning(_v3Tuning);
                else if (keyboard.digit8Key.wasPressedThisFrame && _v31Tuning != null)
                    SelectTuning(_v31Tuning);
                else if (keyboard.hKey.wasPressedThisFrame)
                    LoadLayout(WallLayout);
                else if (keyboard.vKey.wasPressedThisFrame)
                    LoadLayout(VolumeWallLayout);
                else if (keyboard.cKey.wasPressedThisFrame)
                    LoadLayout(DiscLayout);
                else if (keyboard.iKey.wasPressedThisFrame)
                    LoadLayout(SolidDemoLayout);
                else if (keyboard.pKey.wasPressedThisFrame)
                    LoadLayout(DynamicDemoLayout);
                else if (keyboard.mKey.wasPressedThisFrame)
                {
                    _movingPanel = !_movingPanel;
                    LoadLayout(ComparisonLayout);
                }
                else if (_resetKey != Key.None && keyboard[_resetKey].wasPressedThisFrame)
                    ResetSandbox();
                else if (keyboard.qKey.wasPressedThisFrame)
                    BeginPass(1.25f, false);
                else if (keyboard.wKey.wasPressedThisFrame)
                    BeginPass(4.17f, false);
                else if (keyboard.eKey.wasPressedThisFrame)
                    BeginPass(9.17f, false);
                else if (keyboard.tKey.wasPressedThisFrame)
                    BeginPass(12.50f, false);
                else if (keyboard.yKey.wasPressedThisFrame)
                    BeginPass(12.50f, true);
            }

            AdvancePass(Time.deltaTime);
        }

        private void SelectTuning(GameplayTuning tuning)
        {
            _selectedTuning = tuning;
            ResetSandbox();
        }

        private void BeginPass(float speed, bool reverse)
        {
            ResetSandboxAt(PassTarget(PassStartY));
            _passSpeed = speed;
            _reversePass = reverse;
        }

        private void AdvancePass(float deltaTime)
        {
            if (_passSpeed <= 0f)
                return;

            if (_passFinished)
            {
                CancelPass();
                return;
            }

            _passDistance += _passSpeed * deltaTime;
            float turnDistance = ReversalY - PassStartY;
            float length = _reversePass ? 2f * turnDistance : PassEndY - PassStartY;
            float distance = Mathf.Min(_passDistance, length);
            if (_reversePass && distance > turnDistance)
                distance = length - distance;
            GameController.Instance.SetSandboxHoleTarget(PassTarget(PassStartY + distance));
            _passFinished = _passDistance >= length;
        }

        private Vector3 PassTarget(float y) => transform.TransformPoint(new Vector3(0f, y, 0f));

        private void CancelPass()
        {
            if (GameController.Instance != null)
                GameController.Instance.SetSandboxHoleTarget(null);
            _passSpeed = 0f;
            _passDistance = 0f;
            _passFinished = false;
        }

        private void OnDisable() => CancelPass();

        private void OnGUI()
        {
            if (_hideStats || Event.current.type != EventType.Repaint || _layout == null)
                return;

            System.Array.Clear(_stateCounts, 0, _stateCounts.Length);
            for (int i = 0; i < _simulation.FragmentCount; i++)
                _stateCounts[(int)_simulation.GetState(i)]++;

            GUI.Box(new Rect(6f, 6f, Mathf.Min(246f, Screen.width - 12f), 144f), GUIContent.none);
            GUI.Label(new Rect(12f, 8f, 225f, 21f), _selectedTuning != null ? _selectedTuning.name : "Original Prototype");
            GUI.Label(new Rect(12f, 27f, 225f, 21f), $"Attached {_stateCounts[0]}   Detached {_stateCounts[1]}");
            GUI.Label(new Rect(12f, 46f, 225f, 21f), $"Captured {_stateCounts[2]}   Absorbed {_stateCounts[3]}");
            GUI.Label(new Rect(12f, 65f, 225f, 21f), "H Flat  V Box  C Disc  I Solid  P Physics");
            GUI.Label(new Rect(12f, 84f, 225f, 21f), "Q 1.25  W 4.17  E 9.17");
            GUI.Label(new Rect(12f, 103f, 225f, 21f), "T 12.50  Y Rev  4–8 Profiles  R Reset");
            GUI.Label(new Rect(12f, 122f, 240f, 21f), $"F1–F3 Look {_look + 1}   Tab Hide HUD");
        }

        // Authored motion and physics bodies are rebuilt from their prefab instead of rewound in place.
        private static bool RebuildsOnReset(int variant) => variant is SolidDemoLayout or DynamicDemoLayout;

        [ContextMenu("Reset Fragments (Play Mode)")]
        private void ResetSandbox() => ResetSandboxAt(null);

        private void ResetSandboxAt(Vector3? startTarget)
        {
            if (!Application.isPlaying || GameController.Instance == null)
                return;

            if (_movingPanel || RebuildsOnReset(_layoutIndex))
                LoadLayoutAt(_layoutIndex, startTarget);
            else
            {
                CancelPass();
                GameController.Instance.ResetAbsorption(_selectedTuning, startTarget);
            }
        }
    }
}
