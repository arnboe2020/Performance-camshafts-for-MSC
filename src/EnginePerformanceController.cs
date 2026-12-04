using System;
using System.Reflection;
using MSCLoader;
using UnityEngine;

namespace PerformanceCamshafts
{
    /// <summary>
    /// Applies Stage 1 / Stage 2 horsepower, torque, and RPM limit changes to the Satsuma Drivetrain.
    /// Scales Drivetrain.powerMultiplier cleanly alongside peak RPM and rev limiter targets so
    /// upgrades stack with carbs/exhaust/wear without double-compounding.
    /// </summary>
    public sealed class EnginePerformanceController
    {
        private Component _drivetrain;
        private CamshaftStage _activeStage = CamshaftStage.Stock;
        private CamshaftStage _lastAppliedStage = CamshaftStage.Stock;

        private FieldInfo _fPowerMultiplier;
        private FieldInfo _fMaxPower;
        private FieldInfo _fMaxPowerRpm;
        private FieldInfo _fMaxTorque;
        private FieldInfo _fMaxTorqueRpm;
        private FieldInfo _fMaxRpm;
        private FieldInfo _fRevLimiter;
        private FieldInfo _fRevLimiterRpm;

        private bool _hasBaseline;
        private float _basePowerMultiplier = 1f;
        private float _baseMaxPower;
        private float _baseMaxPowerRpm;
        private float _baseMaxTorque;
        private float _baseMaxTorqueRpm;
        private float _baseMaxRpm;
        private float _baseRevLimiterRpm;

        private float _writtenPowerMultiplier = 1f;
        private float _writtenMaxPower;
        private float _writtenMaxPowerRpm;
        private float _writtenMaxTorque;
        private float _writtenMaxTorqueRpm;
        private float _writtenMaxRpm;
        private float _writtenRevLimiterRpm;

        public void SetActiveStage(CamshaftStage stage)
        {
            _activeStage = stage;
        }

        public CamshaftStage GetActiveStage()
        {
            return _activeStage;
        }

        /// <summary>
        /// Called in FixedUpdate and LateUpdate so Drivetrain physics always see active cam specs
        /// while still respecting MSC's own AFR/wear/parts updates.
        /// </summary>
        public void ApplyTick()
        {
            if (_drivetrain == null && !TryBindDrivetrain())
            {
                return;
            }

            float curPowerMult = _fPowerMultiplier != null ? GetFloat(_fPowerMultiplier, 1f) : 1f;
            float curPower = GetFloat(_fMaxPower, 0f);
            float curPowerRpm = GetFloat(_fMaxPowerRpm, 0f);
            float curTorque = GetFloat(_fMaxTorque, 0f);
            float curTorqueRpm = GetFloat(_fMaxTorqueRpm, 0f);
            float curMaxRpm = GetFloat(_fMaxRpm, 0f);
            float curRevLimiterRpm = GetFloat(_fRevLimiterRpm, 0f);

            if (curPower <= 0f || curTorque <= 0f || curPowerMult <= 0f)
            {
                return;
            }

            if (!_hasBaseline)
            {
                _basePowerMultiplier = curPowerMult;
                _baseMaxPower = curPower;
                _baseMaxPowerRpm = curPowerRpm;
                _baseMaxTorque = curTorque;
                _baseMaxTorqueRpm = curTorqueRpm;
                _baseMaxRpm = curMaxRpm;
                _baseRevLimiterRpm = curRevLimiterRpm;

                _writtenPowerMultiplier = curPowerMult;
                _writtenMaxPower = curPower;
                _writtenMaxPowerRpm = curPowerRpm;
                _writtenMaxTorque = curTorque;
                _writtenMaxTorqueRpm = curTorqueRpm;
                _writtenMaxRpm = curMaxRpm;
                _writtenRevLimiterRpm = curRevLimiterRpm;
                _hasBaseline = true;

                ModConsole.Log(string.Format(
                    "[PerformanceCamshafts] Drivetrain bound | Stage={0} | PowerMult={1:F2} | MaxPower={2:F1}@{3:F0}RPM | MaxTorque={4:F1}@{5:F0}RPM | MaxRPM={6:F0}",
                    _activeStage,
                    _basePowerMultiplier,
                    _baseMaxPower,
                    _baseMaxPowerRpm,
                    _baseMaxTorque,
                    _baseMaxTorqueRpm,
                    _baseMaxRpm
                ));
            }
            else
            {
                if (_fPowerMultiplier != null && Mathf.Abs(curPowerMult - _writtenPowerMultiplier) > 0.002f)
                {
                    _basePowerMultiplier = curPowerMult;
                }
                if (Mathf.Abs(curPower - _writtenMaxPower) > 0.05f) _baseMaxPower = curPower;
                if (Mathf.Abs(curPowerRpm - _writtenMaxPowerRpm) > 0.5f) _baseMaxPowerRpm = curPowerRpm;
                if (Mathf.Abs(curTorque - _writtenMaxTorque) > 0.05f) _baseMaxTorque = curTorque;
                if (Mathf.Abs(curTorqueRpm - _writtenMaxTorqueRpm) > 0.5f) _baseMaxTorqueRpm = curTorqueRpm;
                if (Mathf.Abs(curMaxRpm - _writtenMaxRpm) > 0.5f) _baseMaxRpm = curMaxRpm;
                if (_fRevLimiterRpm != null && Mathf.Abs(curRevLimiterRpm - _writtenRevLimiterRpm) > 0.5f)
                {
                    _baseRevLimiterRpm = curRevLimiterRpm;
                }
            }

            CamshaftSpec spec = CamshaftCatalog.GetSpec(_activeStage);

            bool hasPowerMultField = _fPowerMultiplier != null;
            float targetPowerMult = spec != null && hasPowerMultField
                ? _basePowerMultiplier * spec.HorsepowerMultiplier
                : _basePowerMultiplier;

            // Only scale maxPower/maxTorque directly if Drivetrain lacks powerMultiplier; otherwise keep base values
            // so powerMultiplier scales the dyno HP cleanly without compounding or fighting RPM shifts.
            float targetPower = (spec != null && !hasPowerMultField)
                ? _baseMaxPower * spec.HorsepowerMultiplier
                : _baseMaxPower;
            float targetTorque = (spec != null && !hasPowerMultField)
                ? _baseMaxTorque * spec.TorqueMultiplier
                : _baseMaxTorque;

            float targetPowerRpm = spec != null ? _baseMaxPowerRpm + spec.PeakPowerRpmBonus : _baseMaxPowerRpm;
            float targetTorqueRpm = spec != null ? _baseMaxTorqueRpm + spec.PeakTorqueRpmBonus : _baseMaxTorqueRpm;
            float targetMaxRpm = spec != null ? Mathf.Max(_baseMaxRpm, spec.TargetMaxRpm) : _baseMaxRpm;
            float targetRevLimiterRpm = spec != null ? Mathf.Max(_baseRevLimiterRpm, spec.TargetRevLimiterRpm) : _baseRevLimiterRpm;

            bool stageChanged = _activeStage != _lastAppliedStage;
            bool externallyModified =
                (hasPowerMultField && Mathf.Abs(curPowerMult - targetPowerMult) > 0.002f) ||
                Mathf.Abs(curPower - targetPower) > 0.05f ||
                Mathf.Abs(curTorque - targetTorque) > 0.05f ||
                Mathf.Abs(curPowerRpm - targetPowerRpm) > 0.5f ||
                Mathf.Abs(curTorqueRpm - targetTorqueRpm) > 0.5f ||
                Mathf.Abs(curMaxRpm - targetMaxRpm) > 0.5f;

            if (stageChanged || externallyModified)
            {
                if (hasPowerMultField)
                {
                    SetFloat(_fPowerMultiplier, targetPowerMult);
                }
                SetFloat(_fMaxPower, targetPower);
                SetFloat(_fMaxPowerRpm, targetPowerRpm);
                SetFloat(_fMaxTorque, targetTorque);
                SetFloat(_fMaxTorqueRpm, targetTorqueRpm);
                SetFloat(_fMaxRpm, targetMaxRpm);

                if (_fRevLimiter != null && spec != null)
                {
                    _fRevLimiter.SetValue(_drivetrain, true);
                }
                if (_fRevLimiterRpm != null)
                {
                    SetFloat(_fRevLimiterRpm, targetRevLimiterRpm);
                }

                _writtenPowerMultiplier = targetPowerMult;
                _writtenMaxPower = targetPower;
                _writtenMaxPowerRpm = targetPowerRpm;
                _writtenMaxTorque = targetTorque;
                _writtenMaxTorqueRpm = targetTorqueRpm;
                _writtenMaxRpm = targetMaxRpm;
                _writtenRevLimiterRpm = targetRevLimiterRpm;

                if (stageChanged)
                {
                    ModConsole.Log(string.Format(
                        "[PerformanceCamshafts] Engine Stage -> {0} | PowerMult={1:F2} | MaxPowerRPM={2:F0} | MaxRPM={3:F0} | Limiter={4:F0}",
                        _activeStage,
                        targetPowerMult,
                        targetPowerRpm,
                        targetMaxRpm,
                        targetRevLimiterRpm
                    ));
                }

                _lastAppliedStage = _activeStage;
            }
        }

        private bool TryBindDrivetrain()
        {
            GameObject satsuma = GameObject.Find("SATSUMA(557kg, 248)");
            if (satsuma == null) return false;

            _drivetrain = satsuma.GetComponent("Drivetrain");
            if (_drivetrain == null) return false;

            Type dtType = _drivetrain.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            _fPowerMultiplier = dtType.GetField("powerMultiplier", flags);
            _fMaxPower = dtType.GetField("maxPower", flags);
            _fMaxPowerRpm = dtType.GetField("maxPowerRPM", flags);
            _fMaxTorque = dtType.GetField("maxTorque", flags);
            _fMaxTorqueRpm = dtType.GetField("maxTorqueRPM", flags);
            _fMaxRpm = dtType.GetField("maxRPM", flags);
            _fRevLimiter = dtType.GetField("revLimiter", flags);
            _fRevLimiterRpm = dtType.GetField("revLimiterRPM", flags);

            return _fMaxPower != null && _fTorqueValid();
        }

        private bool _fTorqueValid()
        {
            return _fMaxTorque != null;
        }

        private float GetFloat(FieldInfo field, float fallback)
        {
            if (field == null || _drivetrain == null) return fallback;
            object val = field.GetValue(_drivetrain);
            return val is float ? (float)val : fallback;
        }

        private void SetFloat(FieldInfo field, float value)
        {
            if (field == null || _drivetrain == null) return;
            field.SetValue(_drivetrain, value);
        }
    }
}
