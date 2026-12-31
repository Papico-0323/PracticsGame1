using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Deterministic autopilot ("Moco Pilot") that drives SnowballController using only
    /// standard lateral/throttle inputs (no physics cheats).
    /// Toggle with M key; any manual movement key (WASD / Arrow keys) immediately returns control to the player.
    /// </summary>
    public class MocoAutopilot : MonoBehaviour
    {
        private struct ObstacleBoundsInfo
        {
            public Vector3 Center;
            public float HalfWidthX;
            public float MinZ;
            public float MaxZ;
        }

        [Header("References")]
        [SerializeField] private SnowballController snowball;
        [SerializeField] private SnowSurface snowSurface;
        [SerializeField] private Text statusText;
        [SerializeField] private string activeLabel = "MOCO PILOT ON";

        [Header("Lookahead & Candidate Lines")]
        [SerializeField] private float lookAheadDistance = 34f;
        [SerializeField] private float behindMargin = 1.5f;
        [SerializeField] private float candidateMinX = -6f;
        [SerializeField] private float candidateMaxX = 6f;
        [SerializeField] private float candidateStep = 1f;
        [SerializeField] private float safetyMargin = 0.9f;
        [SerializeField] private float fallbackDeepSnowHalfWidth = 4f;

        [Header("Line Evaluation Weights")]
        [SerializeField] private float deepSnowWeight = 12f;
        [SerializeField] private float centerBiasWeight = 0.4f;
        [SerializeField] private float clearanceWeight = 18f;
        [SerializeField] private float maxClearanceCredit = 3.5f;
        [SerializeField] private float collisionPenalty = 120f;
        [SerializeField] private float moveCostWeight = 1.6f;

        [Header("PD Steering Control")]
        [SerializeField] private float steeringKp = 0.65f;
        [SerializeField] private float steeringKd = 0.18f;

        [Header("Throttle & Braking")]
        [SerializeField] private float boostMaxError = 1.2f;
        [SerializeField] private float imminentThreatDistance = 22f;
        [SerializeField] private float brakeErrorThreshold = 1.2f;
        [SerializeField] private float hardBrakeErrorThreshold = 3.0f;
        [SerializeField] private float minSpeedForBrake = 9f;

        [Header("Stuck Detection & Escape")]
        [SerializeField] private float startupGraceSeconds = 1.0f;
        [SerializeField] private float stuckSpeedThreshold = 1.5f;
        [SerializeField] private float stuckDurationThreshold = 0.8f;
        [SerializeField] private float escapeDuration = 1.2f;
        [SerializeField] private float escapeLookAheadDistance = 6.0f;
        [SerializeField] private float escapeCourseHalfWidth = 10.0f;
        [SerializeField] private float recoveryResetSeconds = 1.5f;

        private readonly List<ObstacleBoundsInfo> obstacles = new List<ObstacleBoundsInfo>();
        private bool isAutopilotActive;
        private float currentTargetX;

        private float activeElapsedTime;
        private float stuckTimer;
        private float escapeTimer;
        private float escapeDirection = 1f;
        private float lastEscapeDirection;
        private int consecutiveStuckCount;
        private float smoothDrivingTimer;

        public bool IsAutopilotActive => isAutopilotActive;
        public bool IsEscaping => escapeTimer > 0f;
        public float CurrentTargetX => currentTargetX;

        public void ConfigureReferences(SnowballController snowballController, SnowSurface surface, Text pilotStatusLabel)
        {
            snowball = snowballController;
            snowSurface = surface;
            statusText = pilotStatusLabel;
        }

        private void Awake()
        {
            if (snowball == null)
            {
                snowball = GetComponent<SnowballController>();
            }

            if (snowball == null)
            {
                snowball = FindFirstObjectByType<SnowballController>();
            }

            if (snowSurface == null)
            {
                snowSurface = FindFirstObjectByType<SnowSurface>();
            }
        }

        private void Start()
        {
            RefreshObstacles();
            SetAutopilotActive(false);
        }

        private void OnDisable()
        {
            if (snowball != null && snowball.UseExternalInput)
            {
                snowball.SetExternalInputEnabled(false);
            }
        }

        public void RefreshObstacles()
        {
            obstacles.Clear();
            Obstacle[] foundObstacles = FindObjectsByType<Obstacle>(FindObjectsSortMode.None);
            for (int i = 0; i < foundObstacles.Length; i++)
            {
                Obstacle obs = foundObstacles[i];
                if (obs == null || !obs.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Collider[] colliders = obs.GetComponentsInChildren<Collider>();
                if (colliders == null || colliders.Length == 0)
                {
                    continue;
                }

                Bounds combined = colliders[0].bounds;
                for (int j = 1; j < colliders.Length; j++)
                {
                    if (colliders[j] != null && colliders[j].enabled)
                    {
                        combined.Encapsulate(colliders[j].bounds);
                    }
                }

                obstacles.Add(new ObstacleBoundsInfo
                {
                    Center = combined.center,
                    HalfWidthX = combined.extents.x,
                    MinZ = combined.min.z,
                    MaxZ = combined.max.z
                });
            }
        }

        private void Update()
        {
            HandleKeyboardControls();

            if (!isAutopilotActive || snowball == null)
            {
                return;
            }

            if (snowball.IsStopped)
            {
                snowball.SetExternalInput(0f, 0f);
                return;
            }

            activeElapsedTime += Time.deltaTime;

            if (UpdateStuckAndEscape())
            {
                return;
            }

            ComputeAndApplyInputs();
        }

        private void HandleKeyboardControls()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.mKey.wasPressedThisFrame)
            {
                SetAutopilotActive(!isAutopilotActive);
                return;
            }

            if (isAutopilotActive && IsManualMovementKeyPressed(keyboard))
            {
                SetAutopilotActive(false);
            }
        }

        private static bool IsManualMovementKeyPressed(Keyboard keyboard)
        {
            return keyboard.aKey.isPressed ||
                   keyboard.dKey.isPressed ||
                   keyboard.wKey.isPressed ||
                   keyboard.sKey.isPressed ||
                   keyboard.leftArrowKey.isPressed ||
                   keyboard.rightArrowKey.isPressed ||
                   keyboard.upArrowKey.isPressed ||
                   keyboard.downArrowKey.isPressed;
        }

        public void SetAutopilotActive(bool active)
        {
            isAutopilotActive = active;
            ResetStuckState();

            if (snowball != null)
            {
                snowball.SetExternalInputEnabled(active);
                if (!active)
                {
                    snowball.SetExternalInput(0f, 0f);
                }
            }

            UpdateStatusHud();
        }

        private void ResetStuckState()
        {
            activeElapsedTime = 0f;
            stuckTimer = 0f;
            escapeTimer = 0f;
            consecutiveStuckCount = 0;
            smoothDrivingTimer = 0f;
        }

        private void UpdateStatusHud()
        {
            if (statusText == null)
            {
                return;
            }

            statusText.text = isAutopilotActive ? activeLabel : string.Empty;
            statusText.gameObject.SetActive(isAutopilotActive);
        }

        private bool UpdateStuckAndEscape()
        {
            if (escapeTimer > 0f)
            {
                escapeTimer = Mathf.Max(0f, escapeTimer - Time.deltaTime);
                snowball.SetExternalInput(escapeDirection, 0f);
                return true;
            }

            if (activeElapsedTime < startupGraceSeconds)
            {
                stuckTimer = 0f;
                return false;
            }

            float forwardSpeed = snowball.CurrentForwardSpeed;
            if (forwardSpeed < stuckSpeedThreshold)
            {
                stuckTimer += Time.deltaTime;
                smoothDrivingTimer = 0f;

                if (stuckTimer >= stuckDurationThreshold)
                {
                    StartEscape();
                    return true;
                }
            }
            else
            {
                stuckTimer = 0f;
                if (consecutiveStuckCount > 0 && forwardSpeed >= stuckSpeedThreshold * 2f)
                {
                    smoothDrivingTimer += Time.deltaTime;
                    if (smoothDrivingTimer >= recoveryResetSeconds)
                    {
                        consecutiveStuckCount = 0;
                        smoothDrivingTimer = 0f;
                    }
                }
            }

            return false;
        }

        private void StartEscape()
        {
            if (consecutiveStuckCount > 0 && Mathf.Abs(lastEscapeDirection) > 0.5f)
            {
                escapeDirection = -lastEscapeDirection;
            }
            else
            {
                escapeDirection = ChooseEscapeDirection(snowball.transform.position);
            }

            lastEscapeDirection = escapeDirection;
            consecutiveStuckCount++;
            stuckTimer = 0f;
            smoothDrivingTimer = 0f;
            escapeTimer = Mathf.Max(0.1f, escapeDuration);

            snowball.SetExternalInput(escapeDirection, 0f);
        }

        private float ChooseEscapeDirection(Vector3 ballPos)
        {
            float halfWidth = Mathf.Max(2f, escapeCourseHalfWidth);
            float leftClearance = Mathf.Max(0f, ballPos.x + halfWidth);
            float rightClearance = Mathf.Max(0f, halfWidth - ballPos.x);

            float lookAhead = Mathf.Max(1f, escapeLookAheadDistance);
            float ballRadius = snowball.CurrentDiameter * 0.5f;

            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstacleBoundsInfo obs = obstacles[i];
                if (obs.MaxZ < ballPos.z - ballRadius || obs.MinZ > ballPos.z + lookAhead)
                {
                    continue;
                }

                float obsLeftEdge = obs.Center.x - obs.HalfWidthX;
                float obsRightEdge = obs.Center.x + obs.HalfWidthX;

                if (obsRightEdge <= ballPos.x)
                {
                    leftClearance = Mathf.Min(leftClearance, ballPos.x - obsRightEdge);
                }
                else if (obsLeftEdge >= ballPos.x)
                {
                    rightClearance = Mathf.Min(rightClearance, obsLeftEdge - ballPos.x);
                }
                else
                {
                    // Directly in front of/overlapping the obstacle: prefer the side closer to clearing its edge
                    float distToClearLeft = (ballPos.x - obsLeftEdge) + ballRadius;
                    float distToClearRight = (obsRightEdge - ballPos.x) + ballRadius;
                    leftClearance -= distToClearLeft * 0.5f;
                    rightClearance -= distToClearRight * 0.5f;
                }
            }

            return rightClearance >= leftClearance ? 1f : -1f;
        }

        private void ComputeAndApplyInputs()
        {
            Vector3 ballPos = snowball.transform.position;
            float ballRadius = snowball.CurrentDiameter * 0.5f;
            float requiredRadius = ballRadius + Mathf.Max(0f, safetyMargin);
            float deepHalfWidth = snowSurface != null ? snowSurface.DeepSnowHalfWidth : fallbackDeepSnowHalfWidth;

            float step = Mathf.Max(0.25f, candidateStep);
            float minX = Mathf.Min(candidateMinX, candidateMaxX);
            float maxX = Mathf.Max(candidateMinX, candidateMaxX);

            float bestScore = float.NegativeInfinity;
            float bestX = Mathf.Clamp(ballPos.x, minX, maxX);

            int steps = Mathf.FloorToInt((maxX - minX) / step) + 1;
            for (int i = 0; i < steps; i++)
            {
                float candidateX = minX + i * step;
                if (candidateX > maxX + 0.0001f)
                {
                    break;
                }

                float score = EvaluateCandidateLine(candidateX, ballPos, requiredRadius, deepHalfWidth);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestX = candidateX;
                }
            }

            currentTargetX = bestX;

            // PD steering controller
            float positionError = currentTargetX - ballPos.x;
            float lateralVelocity = snowball.CurrentLateralSpeed;
            float lateralCommand = Mathf.Clamp(steeringKp * positionError - steeringKd * lateralVelocity, -1f, 1f);

            // Throttle / brake logic
            bool hasImminentThreat = HasImminentObstacleOnCurrentLine(ballPos, requiredRadius);
            float absError = Mathf.Abs(positionError);
            float forwardSpeed = snowball.CurrentForwardSpeed;

            float throttleCommand;
            if ((hasImminentThreat && absError > brakeErrorThreshold && forwardSpeed > minSpeedForBrake) ||
                (absError > hardBrakeErrorThreshold && forwardSpeed > minSpeedForBrake))
            {
                throttleCommand = -1f;
            }
            else if (!hasImminentThreat && absError <= boostMaxError)
            {
                throttleCommand = 1f;
            }
            else
            {
                throttleCommand = 0f;
            }

            snowball.SetExternalInput(lateralCommand, throttleCommand);
        }

        private float EvaluateCandidateLine(float candidateX, Vector3 ballPos, float requiredRadius, float deepHalfWidth)
        {
            // 1. Deep snow preference (+ gentle center tie-breaker)
            float absX = Mathf.Abs(candidateX);
            float deepFactor;
            if (absX <= deepHalfWidth)
            {
                deepFactor = 1f;
            }
            else
            {
                deepFactor = Mathf.Clamp01(1f - (absX - deepHalfWidth) / 4f);
            }

            float score = deepFactor * deepSnowWeight - absX * centerBiasWeight;

            // 2. Movement cost from current lateral position
            score -= Mathf.Abs(candidateX - ballPos.x) * moveCostWeight;

            // 3. Obstacle clearance and collision avoidance within lookahead window
            float lookAhead = Mathf.Max(1f, lookAheadDistance);
            float minEffectiveClearance = maxClearanceCredit;
            bool hasAheadObstacle = false;

            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstacleBoundsInfo obs = obstacles[i];
                float dz = obs.MinZ - ballPos.z;
                if (obs.MaxZ < ballPos.z - behindMargin || dz > lookAhead)
                {
                    continue;
                }

                hasAheadObstacle = true;
                float clampedDz = Mathf.Max(0f, dz);
                float urgency = Mathf.Clamp01(1f - clampedDz / lookAhead);
                float lateralGap = Mathf.Abs(candidateX - obs.Center.x) - (obs.HalfWidthX + requiredRadius);

                if (lateralGap < 0f)
                {
                    float severity = 1f + Mathf.Abs(lateralGap);
                    score -= collisionPenalty * (0.35f + 0.65f * urgency) * severity;
                    minEffectiveClearance = Mathf.Min(minEffectiveClearance, lateralGap);
                }
                else
                {
                    float weightedGap = Mathf.Min(lateralGap, maxClearanceCredit);
                    float adjustedClearance = Mathf.Lerp(maxClearanceCredit, weightedGap, 0.35f + 0.65f * urgency);
                    minEffectiveClearance = Mathf.Min(minEffectiveClearance, adjustedClearance);
                }
            }

            if (hasAheadObstacle && minEffectiveClearance > 0f)
            {
                score += (minEffectiveClearance / Mathf.Max(0.1f, maxClearanceCredit)) * clearanceWeight;
            }
            else if (!hasAheadObstacle)
            {
                score += clearanceWeight;
            }

            return score;
        }

        private bool HasImminentObstacleOnCurrentLine(Vector3 ballPos, float requiredRadius)
        {
            float threatDist = Mathf.Max(1f, imminentThreatDistance);
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstacleBoundsInfo obs = obstacles[i];
                float dz = obs.MinZ - ballPos.z;
                if (obs.MaxZ < ballPos.z || dz > threatDist)
                {
                    continue;
                }

                float lateralGap = Mathf.Abs(ballPos.x - obs.Center.x) - (obs.HalfWidthX + requiredRadius);
                if (lateralGap < 0f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
