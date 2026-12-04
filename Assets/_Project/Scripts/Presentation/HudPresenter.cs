using System;
using System.Collections.Generic;
using SugarDash.App;
using SugarDash.Domain.Config;
using SugarDash.Domain.Events;
using SugarDash.Domain.Hypo;
using UnityEngine;
using UnityEngine.UI;

namespace SugarDash.Presentation
{
    /// <summary>
    /// 표시 혈당바, 게이지 경고, 측정기 버튼. 혈당바는 표시 혈당(지연된 값)만 보여 주고,
    /// 측정기를 누르면 그때의 실제 혈당을 보여 준다.
    /// </summary>
    public sealed class HudPresenter : MonoBehaviour
    {
        [SerializeField] private Slider glucoseBar;
        [SerializeField] private Text glucoseText;
        [SerializeField] private Text warningText;
        [SerializeField] private Button meterButton;
        [SerializeField] private Text meterText;
        [SerializeField] private Text statusText;
        [Tooltip("점수 표시. 비워 두면 표시하지 않는다.")]
        [SerializeField] private Text scoreText;
        [Tooltip("재개 카운트다운 숫자(3·2·1). 비워 두면 표시하지 않는다.")]
        [SerializeField] private Text countdownText;
        [Tooltip("측정 결과 글자를 보여 주는 시간(초). 지나면 지운다.")]
        [SerializeField] private float meterTextShowSec = 3f;

        [Header("혈당 바 색상")]
        [SerializeField] private Image glucoseFill;
        [SerializeField] private Color normalGlucoseColor;
        [SerializeField] private Color highGlucoseStartColor;
        [SerializeField] private Color highGlucoseEndColor;

        [Header("2형 피로 말풍선")]
        [SerializeField] private string fatigueMessage = "피곤해요";
        [SerializeField, Min(0.1f)] private float fatigueShowSec = 2f;

        private RunController _run;
        private GameFlowController _flow;
        private int _shownRunCount;
        private float _meterTextHideAt = -1;
        private double _hyperThreshold;
        private double _maxGlucose;

        private string _defaultWarningText;
        private float _fatigueHideAt = -1f;

        private void Awake()
        {
            _defaultWarningText = warningText != null ? warningText.text : string.Empty;
        }

        /// <summary>GameBootstrapper가 연결한다. 반환값을 Dispose하면 구독과 버튼 연결을 해제한다.</summary>
        public IDisposable Bind(RunController run, GameFlowController flow, DomainEventBus bus,
            GlucoseLevelConfig levels)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));

            glucoseBar.minValue = (float)levels.Min;
            glucoseBar.maxValue = (float)levels.Max;
            glucoseBar.interactable = false;
            _hyperThreshold = levels.HyperThreshold;
            _maxGlucose = levels.Max;

            meterText.text = "";
            meterButton.onClick.AddListener(OnMeter);

            var subscriptions = new List<IDisposable>
            {
                bus.Subscribe<MeterPressed>(e =>
                {
                    meterText.text = $"측정: {e.Measured:0} mg/dL";
                    _meterTextHideAt = Time.time + meterTextShowSec;
                }),
            };

            return new Unbinder(() =>
            {
                foreach (var subscription in subscriptions) subscription.Dispose();
                meterButton.onClick.RemoveListener(OnMeter);
                _run = null;
                _flow = null;
            });
        }

        /// <summary>2형 신호가 발생했을 때 피로 말풍선을 잠시 표시한다.</summary>
        public void ShowFatigueBubble()
        {
        if (warningText == null) return;

            warningText.text = fatigueMessage;
            warningText.enabled = true;
            _fatigueHideAt = Time.unscaledTime + fatigueShowSec;
        }
        private void Update()
        {
            if (_run == null) return;

            if (_flow.IsShowingResult)
            {
                meterButton.interactable = false;
                if (countdownText != null) countdownText.text = "";
                if (scoreText != null && _flow.LastScore != null)
                    scoreText.text = $"점수 {(int)Math.Floor(_flow.LastScore.Value)}";
                return;
            }

            if (_run.RunCount != _shownRunCount)
            {
                _shownRunCount = _run.RunCount;
                ClearMeterText();
            }

            if (_meterTextHideAt >= 0 && Time.time >= _meterTextHideAt) ClearMeterText();

            double displayed = _run.Displayed;
            glucoseBar.value = (float)displayed;
            glucoseText.text = $"{displayed:0} mg/dL";
            ApplyGlucoseBarColor(displayed);
            UpdateWarningText();

            var phase = _run.Phase;
            meterButton.interactable = _run.State == RunState.Running &&
                                       (phase == HypoPhase.Idle || phase == HypoPhase.Recognize ||
                                        phase == HypoPhase.Grace);

            if (scoreText != null) scoreText.text = $"점수 {(int)Math.Floor(_run.Score)}";

            if (countdownText != null)
            {
                int? number = AnswerFeedbackText.CountdownNumber(_run.ResumeCountdownRemaining);
                countdownText.text = number.HasValue ? number.Value.ToString() : "";
            }

            statusText.text = _run.State == RunState.Paused ? "잠시 멈춤" : "";
        }

        private void UpdateWarningText()
        {
            if (warningText == null) return;

            bool isFatigueVisible =
            _fatigueHideAt >= 0f && Time.unscaledTime < _fatigueHideAt;

            if (!isFatigueVisible && _fatigueHideAt >= 0f)
        {
        _fatigueHideAt = -1f;
        warningText.text = _defaultWarningText;
        }

        warningText.enabled = isFatigueVisible || _run.IsGaugeWarningOn;
        }
        private void ApplyGlucoseBarColor(double displayed)
        {
            if (glucoseFill == null) return;

            if (displayed < _hyperThreshold)
            {
                glucoseFill.color = normalGlucoseColor;
                return;
            }

            float progress = Mathf.InverseLerp(
                (float)_hyperThreshold,
                (float)_maxGlucose,
                (float)displayed);

            glucoseFill.color = Color.Lerp(
                highGlucoseStartColor,
                highGlucoseEndColor,
                progress);
        }

        private void OnMeter() => _run?.PressMeter();

        private void ClearMeterText()
        {
            meterText.text = "";
            _meterTextHideAt = -1;
        }
    }
}
