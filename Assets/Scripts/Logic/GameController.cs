using System;
using Infrastructure.Services.GameInput;
using Logic.Balloon;
using Logic.Level;
using Logic.Level.Fragments;
using Logic.Level.InteractableObjects;
using Logic.Player;
using UI;
using UnityEngine;
using UnityEngine.Serialization;

namespace Logic
{
    public enum GamePhase { Preparing, Playing, Failed, Completed }

    [DefaultExecutionOrder(-50)]
    public class GameController : MonoBehaviour
    {
        public static GameController Instance { get; private set; }

        [SerializeField] private GameplayTuning _tuning;
        [SerializeField] private BalloonMotor _balloon;
        [SerializeField] private CameraFollow _camera;
        [FormerlySerializedAs("_blackHole")]
        [SerializeField] private PlayerController _player;
        [SerializeField] private FragmentSimulation _fragments;
        [SerializeField] private LevelDefinition _levelDefinition;
        [SerializeField] private ProceduralLevelSettings _proceduralLevels;
        [SerializeField] private Transform _finishMarker;
        [SerializeField] private BalloonCollision _collision;
        [FormerlySerializedAs("_hud")]
        [SerializeField] private GameUI _ui;
        [SerializeField, Min(1)] private int _targetFrameRate = 60;

        // Give result feedback a head start before preparing the next attempt.
        private const float NextAttemptPrepareDelay = 0.3f;

        private IPlayerInput _input;
        private LevelManager _level;
        private LevelSequence _levels;
        private LevelLayout _nextLevelLayout;
        private float _resultTime;
        private bool _nextAttemptPrepared;
        private ObstacleMotion[] _motions = Array.Empty<ObstacleMotion>();
        private Obstacle[] _solids = Array.Empty<Obstacle>();
        private Vector3? _sandboxHoleTarget;
        private bool _isRunning;
        private int _previousFrameRate;
        private int _previousVSyncCount;

        internal event Action<GamePhase> PhaseChanged;
        internal GamePhase Phase { get; private set; } = GamePhase.Preparing;
        internal int LevelNumber { get; private set; }
        internal int AbsorbedCount => _fragments != null ? _fragments.AbsorbedCount : 0;
        internal float Progress => _level != null
            ? Mathf.InverseLerp(_level.StartPosition.y, _level.FinishY, _balloon.Position.y)
            : 0f;
        internal Vector2 HoleViewportPosition => _camera.View.WorldToViewportPoint(_player.Position);
        internal Vector2 BalloonViewportPosition => _camera.View.WorldToViewportPoint(_balloon.Position);

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (!TryValidate(out bool hasLevel))
                return;

            _previousFrameRate = Application.targetFrameRate;
            _previousVSyncCount = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = _targetFrameRate;

            _input = InputProviderResolver.Input;
            if (hasLevel)
            {
                _level = new LevelManager(_finishMarker);
                _levels = new LevelSequence(_levelDefinition, new LevelGenerator(_proceduralLevels, _tuning.BalloonSpeed));
            }

            _isRunning = true;
            if (_ui != null && _ui.IsWired)
                _ui.Bind(this);

            Begin();
        }

        private bool TryValidate(out bool hasLevel)
        {
            hasLevel = _levelDefinition != null || _finishMarker != null;

            if (_tuning == null || _balloon == null || _camera == null || InputProviderResolver.Instance == null ||
                _player == null || !_player.HasVisual)
            {
                Debug.LogError("GameController requires tuning, a balloon, camera follow, an InputProviderResolver, and a player with a visual.", this);
                return false;
            }

            Camera view = _camera.GetComponent<Camera>();
            if (!view.orthographic || Quaternion.Angle(view.transform.rotation, Quaternion.identity) > 0.01f)
            {
                Debug.LogError("The gameplay camera must be orthographic and face +Z with world +Y up.", _camera);
                return false;
            }

            if (hasLevel && (_levelDefinition == null || !_levelDefinition.IsValid() || _fragments == null ||
                _collision == null || _finishMarker == null || _ui == null || !_ui.IsWired))
            {
                Debug.LogError("Gameplay requires a valid level definition, fragment simulation, balloon collision, finish marker, and wired UI.", this);
                return false;
            }

            if (hasLevel && _proceduralLevels == null)
            {
                Debug.LogError("Gameplay requires procedural level settings for levels after the first.", this);
                return false;
            }

            if (hasLevel && !_proceduralLevels.TryValidate(out string problems))
            {
                Debug.LogError($"Procedural level settings are invalid:\n{problems}", _proceduralLevels);
                return false;
            }

            return true;
        }

        private void Update()
        {
            if (_isRunning)
                Tick(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (_isRunning)
                FixedTick(Time.fixedDeltaTime);
        }

        private void Begin()
        {
            _balloon.Initialize(_tuning);
            _camera.Initialize();
            if (_level != null)
                SelectLevel(1);
            PrepareAttempt();
        }

        private void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            if (Phase is GamePhase.Failed or GamePhase.Completed)
            {
                _fragments.FinishCaptureVisuals(deltaTime, _player.Position);
                _resultTime += deltaTime;
                if (!_nextAttemptPrepared && _resultTime >= NextAttemptPrepareDelay)
                    PrepareNextAttempt();
                return;
            }

            if (Phase != GamePhase.Playing)
                return;

            Vector3 previousBalloonPosition = _balloon.Position;
            _balloon.Advance(deltaTime);
            foreach (ObstacleMotion motion in _motions)
            {
                if (!motion.IsPhysicsDriven)
                    motion.Advance(deltaTime);
            }

            _camera.Follow(_balloon.Position);
            _player.Move(_camera.View, _sandboxHoleTarget);
            if (_fragments != null)
                _fragments.Advance(deltaTime, _player.Position);

            if (_level != null)
            {
                if (_collision.HasContact(_fragments, _solids, previousBalloonPosition, _balloon.Position))
                    EndAttempt(GamePhase.Failed);
                else if (_balloon.Position.y >= _level.FinishY)
                    EndAttempt(GamePhase.Completed);
            }

            // Solid sweeps span one gameplay step, including any movement made by Unity Physics.
            foreach (Obstacle solid in _solids)
                solid.RecordSolidPoses();
        }

        private void FixedTick(float deltaTime)
        {
            if (Phase != GamePhase.Playing)
                return;

            foreach (ObstacleMotion motion in _motions)
            {
                if (motion.IsPhysicsDriven)
                    motion.Advance(deltaTime);
            }

            _fragments?.ApplyHolePull(_player.Position);
        }

        internal void RequestRestart()
        {
            if (Phase is GamePhase.Failed or GamePhase.Completed)
                PrepareAttempt();
        }

        internal void RequestNextLevel()
        {
            if (Phase != GamePhase.Completed || _level == null)
                return;

            SelectLevel(LevelNumber + 1);
            PrepareAttempt();
        }

        // The selected layout is kept until the next level is chosen, so every Retry rebuilds the same configuration.
        private void SelectLevel(int levelNumber)
        {
            LevelLayout layout = _nextLevelLayout != null && _nextLevelLayout.LevelNumber == levelNumber
                ? _nextLevelLayout
                : _levels.Get(levelNumber);
            _nextLevelLayout = null;
            LevelNumber = levelNumber;
            _level.SetLayout(layout);
        }

        // Instantiates the attempt the result button will request, so its frame only activates the prepared level.
        // Completed offers Next Level and Failed offers Retry; any other request falls back to a normal build.
        private void PrepareNextAttempt()
        {
            _nextAttemptPrepared = true;
            if (_level == null)
                return;

            if (Phase == GamePhase.Completed)
            {
                _nextLevelLayout = _levels.Get(LevelNumber + 1);
                _level.Prepare(_nextLevelLayout);
            }
            else
                _level.Prepare(_level.Layout);
        }

        private void PrepareAttempt()
        {
            SetPhase(GamePhase.Preparing);
            _input.StopListening();
            ReleaseAttempt();
            _balloon.ResetPosition(_level?.StartPosition);
            _camera.Follow(_balloon.Position);
            _player.Initialize(_camera.View);

            if (_fragments != null)
                _fragments.Initialize(_tuning, _player.Position);

            if (_level != null)
                BindObstacles(_level.Build(), true);

            _input.StartListening();
            SetPhase(GamePhase.Playing);
        }

        private void EndAttempt(GamePhase outcome)
        {
            _resultTime = 0f;
            _nextAttemptPrepared = false;
            _input.StopListening();
            _fragments.FreezePhysics();
            foreach (Obstacle solid in _solids)
                solid.FreezeBody();
            SetPhase(outcome);
        }

        internal void ResetAbsorption(GameplayTuning sandboxTuning, Vector3? startTarget = null)
        {
            if (!_isRunning || Phase != GamePhase.Playing || _level != null || _fragments == null)
                return;

            _input.ClearGesture();
            _player.Initialize(_camera.View);
            _sandboxHoleTarget = startTarget;
            if (startTarget.HasValue)
                _player.Move(_camera.View, startTarget);
            _fragments.Initialize(sandboxTuning != null ? sandboxTuning : _tuning, _player.Position);
        }

        internal void SetSandboxHoleTarget(Vector3? target)
        {
            if (!_isRunning || _level != null)
                return;

            if (_sandboxHoleTarget.HasValue && !target.HasValue)
                _input.ClearGesture();
            _sandboxHoleTarget = target;
        }

        internal void SetSandboxObstacles(Transform layout, bool animate)
        {
            if (!_isRunning || _level != null)
                return;

            ClearObstacleBindings();
            if (layout != null)
                BindObstacles(layout, animate);
        }

        private void BindObstacles(Transform root, bool animate)
        {
            if (animate)
            {
                _motions = Array.FindAll(root.GetComponentsInChildren<ObstacleMotion>(), motion => motion.isActiveAndEnabled);
                foreach (ObstacleMotion motion in _motions)
                    motion.Initialize(_level != null ? _level.MotionTimeOffset(motion.transform) : 0f);
            }

            Obstacle[] obstacles = root.GetComponentsInChildren<Obstacle>();
            foreach (Obstacle obstacle in obstacles)
                obstacle.Initialize(_fragments, root, animate);
            _solids = Array.FindAll(obstacles, obstacle => obstacle.IsIndestructible);

            foreach (AbsorbableBall ball in root.GetComponentsInChildren<AbsorbableBall>())
                _fragments.RegisterBall(ball);
        }

        private void ReleaseAttempt()
        {
            _level?.Release();
            ClearObstacleBindings();
        }

        private void ClearObstacleBindings()
        {
            _fragments?.ClearRegistrations();
            _motions = Array.Empty<ObstacleMotion>();
            _solids = Array.Empty<Obstacle>();
        }

        private void SetPhase(GamePhase phase)
        {
            if (Phase == phase)
                return;

            Phase = phase;
            PhaseChanged?.Invoke(Phase);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (!_isRunning)
                return;

            if (_ui != null)
                _ui.Unbind();

            // Scene teardown can destroy the presentation before the game controller.
            _isRunning = false;
            Phase = GamePhase.Preparing;
            // The input service is not serialized across an Editor script reload.
            _input?.StopListening();
            ReleaseAttempt();
            _level?.DiscardPrepared();
            Application.targetFrameRate = _previousFrameRate;
            QualitySettings.vSyncCount = _previousVSyncCount;
        }
    }
}
