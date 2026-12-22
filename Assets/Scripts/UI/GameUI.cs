using Logic;
using TMPro;
using UnityEngine;

namespace UI
{
    public sealed class GameUI : MonoBehaviour
    {
        [SerializeField] private GameObject _resultPanel;
        [SerializeField] private TextMeshProUGUI _resultLabel;
        [SerializeField] private UnityEngine.UI.Button _retryButton;
        [SerializeField] private TextMeshProUGUI _actionLabel;
        [SerializeField] private TextMeshProUGUI _levelLabel;
        [SerializeField] private TextMeshProUGUI _score;
        [SerializeField] private TextMeshProUGUI _progressLabel;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private TextMeshProUGUI _resultScore;
        [SerializeField] private TextMeshProUGUI _resultProgress;
        [SerializeField] private UnityEngine.UI.Image _resultAccent;
        [SerializeField] private CanvasGroup _resultGroup;
        [SerializeField] private RectTransform _resultCard;
        [SerializeField] private TextMeshProUGUI _popup;
        [SerializeField] private UnityEngine.UI.Image _impact;
        [SerializeField, Min(1)] private int _pointsPerAbsorbedItem = 1;

        private const float PopupDuration = 0.65f;
        private const float ImpactDuration = 0.24f;
        private const float ResultDuration = 0.22f;
        private static readonly Color32 VictoryAccent = new Color32(197, 232, 159, 255);
        private static readonly Color32 FailureAccent = new Color32(255, 163, 139, 255);

        private GameController _run;
        private int _absorbed;
        private int _displayedPercent;
        private int _popupPoints;
        private float _popupAge;
        private float _impactAge;
        private float _resultAge;
        private bool _subscribed;

        internal bool IsWired => _resultPanel != null && _resultLabel != null && _retryButton != null &&
            _actionLabel != null && _levelLabel != null &&
            _score != null && _progressLabel != null && _progressFill != null && _resultScore != null &&
            _resultProgress != null && _resultAccent != null && _resultGroup != null &&
            _resultCard != null && _popup != null && _impact != null;

        internal void Bind(GameController run)
        {
            Unbind();
            _run = run;
            Subscribe();
        }

        internal void Unbind()
        {
            Unsubscribe();
            _run = null;
            if (_resultPanel != null && _resultPanel.activeSelf)
                _resultPanel.SetActive(false);
            if (_popup != null)
                _popup.gameObject.SetActive(false);
            if (_impact != null)
                _impact.gameObject.SetActive(false);
        }

        private void OnEnable() => Subscribe();
        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (_run == null || !isActiveAndEnabled)
                return;

            _run.PhaseChanged += ShowPhase;
            _retryButton.onClick.AddListener(SubmitResultAction);
            _subscribed = true;
            _absorbed = _run.AbsorbedCount;
            _displayedPercent = -1;
            UpdateScore();
            ShowPhase(_run.Phase);
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
                return;

            _run.PhaseChanged -= ShowPhase;
            if (_retryButton != null)
                _retryButton.onClick.RemoveListener(SubmitResultAction);
            _subscribed = false;
        }

        private void SubmitResultAction()
        {
            if (_run == null)
                return;

            if (_run.Phase == GamePhase.Completed)
                _run.RequestNextLevel();
            else
                _run.RequestRestart();
        }

        private void ShowPhase(GamePhase phase)
        {
            if (phase == GamePhase.Preparing)
            {
                _absorbed = 0;
                UpdateScore();
                UpdateProgress(0f);
            }

            _levelLabel.SetText("LEVEL {0} PROGRESS", _run.LevelNumber);

            bool result = phase is GamePhase.Failed or GamePhase.Completed;
            _resultPanel.SetActive(result);
            _popup.gameObject.SetActive(false);
            _impact.gameObject.SetActive(phase == GamePhase.Failed);
            _popupAge = PopupDuration;
            _impactAge = 0f;
            _resultAge = 0f;

            if (!result)
                return;

            bool failed = phase == GamePhase.Failed;
            _resultLabel.SetText(failed ? "Level {0} Failed" : "Level {0} Complete", _run.LevelNumber);
            _actionLabel.text = failed ? "Retry" : "Next Level";
            _resultAccent.color = failed ? FailureAccent : VictoryAccent;
            _retryButton.image.color = _resultAccent.color;
            _resultProgress.SetText("{0}% of the route", Mathf.RoundToInt(_run.Progress * 100f));
            _resultGroup.alpha = 0f;
            _resultGroup.blocksRaycasts = false;
            _resultCard.localScale = Vector3.one * 0.95f;
            if (failed)
                PlaceEffect(_impact.rectTransform, _run.BalloonViewportPosition);
        }

        private void LateUpdate()
        {
            if (_run == null)
                return;

            float deltaTime = Time.unscaledDeltaTime;
            bool playing = _run.Phase == GamePhase.Playing;
            int count = _run.AbsorbedCount;
            if (count != _absorbed)
            {
                if (playing && count > _absorbed)
                    ShowPoints((count - _absorbed) * _pointsPerAbsorbedItem);
                _absorbed = count;
                UpdateScore();
            }

            if (playing || _resultPanel.activeSelf)
                UpdateProgress(_run.Progress);

            if (_popup.gameObject.activeSelf)
            {
                _popupAge += deltaTime;
                float t = Mathf.Clamp01(_popupAge / PopupDuration);
                _popup.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(64f, 124f, t));
                _popup.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, t));
                if (t >= 1f)
                    _popup.gameObject.SetActive(false);
            }

            if (_impact.gameObject.activeSelf)
            {
                _impactAge += deltaTime;
                float t = Mathf.Clamp01(_impactAge / ImpactDuration);
                _impact.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.45f, Mathf.Sqrt(t));
                _impact.color = new Color(1f, 0.64f, 0.52f, 1f - t);
                if (t >= 1f)
                    _impact.gameObject.SetActive(false);
            }

            if (_resultPanel.activeSelf && _resultAge < ResultDuration && !_impact.gameObject.activeSelf)
            {
                _resultAge += deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, _resultAge / ResultDuration);
                _resultGroup.alpha = t;
                _resultGroup.blocksRaycasts = t >= 1f;
                _resultCard.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, t);
            }
        }

        private void ShowPoints(int points)
        {
            if (_popupAge > 0.16f)
            {
                _popupPoints = 0;
                Vector2 position = _run.HoleViewportPosition;
                position.x = Mathf.Clamp(position.x, 0.10f, 0.90f);
                position.y = Mathf.Min(position.y, 0.72f);
                PlaceEffect(_popup.rectTransform, position);
                _popupAge = 0f;
            }

            _popupPoints += points;
            _popup.SetText("+{0}", _popupPoints);
            _popup.gameObject.SetActive(true);
        }

        private static void PlaceEffect(RectTransform effect, Vector2 position)
        {
            effect.anchorMin = position;
            effect.anchorMax = position;
            effect.anchoredPosition = Vector2.zero;
        }

        private void UpdateScore()
        {
            int points = _absorbed * _pointsPerAbsorbedItem;
            _score.SetText("{0}", _absorbed);
            _resultScore.SetText("{0} absorbed  /  {1} points", _absorbed, points);
        }

        private void UpdateProgress(float progress)
        {
            _progressFill.anchorMax = new Vector2(progress, 1f);
            int percent = Mathf.RoundToInt(progress * 100f);
            if (percent == _displayedPercent)
                return;

            _displayedPercent = percent;
            _progressLabel.SetText("{0}%", percent);
        }
    }
}

