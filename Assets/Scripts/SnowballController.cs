using UnityEngine;
using UnityEngine.InputSystem;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Controls the rolling snowball physics, snow growth, mass scaling, and obstacle impact penalties.
    /// Uses the New Input System (Keyboard.current) matching Active Input Handling = Input System Package.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public class SnowballController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float lateralAcceleration = 22f;
        [SerializeField] private float accelerateForce = 18f;
        [SerializeField] private float brakeDeceleration = 20f;
        [SerializeField] private float downhillAssistAcceleration = 4f;
        [SerializeField] private float maxSpeed = 32f;
        [SerializeField] private float maxLateralSpeed = 14f;

        [Header("Growth & Mass")]
        [SerializeField] private float initialDiameter = 1.0f;
        [SerializeField] private float minDiameter = 0.6f;
        [SerializeField] private float maxDiameter = 3.5f;
        [SerializeField] private float growthPerMeter = 0.018f;
        [SerializeField] private float minSpeedForGrowth = 0.5f;
        [SerializeField] private float baseMass = 1.0f;
        [SerializeField] private float massScaleExponent = 1.8f;

        [Header("Obstacle Impact")]
        [SerializeField] private float minImpactSpeed = 3.5f;
        [SerializeField] private float shrinkOnImpact = 0.35f;
        [SerializeField] private float speedRetentionOnImpact = 0.55f;
        [SerializeField] private float impactInvulnerabilitySeconds = 0.75f;

        private Rigidbody rb;
        private float currentDiameter;
        private bool isOnSnow;
        private float currentSnowMultiplier = 1f;
        private string currentZoneName = "DEEP SNOW";
        private Vector3 groundNormal = Vector3.up;
        private Vector3 lastPosition;
        private float invulnerableTimer;
        private bool isStopped;
        private bool hasShield;
        private float boostTimer;
        private float activeBoostMaxSpeedBonus;

        private float lateralInput;
        private float throttleInput;
        private bool useExternalInput;
        private float externalLateralInput;
        private float externalThrottleInput;

        public float CurrentDiameter => currentDiameter;
        public float InitialDiameter => initialDiameter;
        public float MaxDiameter => maxDiameter;
        public float CurrentSpeed => rb != null ? rb.linearVelocity.magnitude : 0f;
        public float CurrentLateralSpeed => rb != null ? rb.linearVelocity.x : 0f;
        public float CurrentForwardSpeed => rb != null ? rb.linearVelocity.z : 0f;
        public string CurrentZoneName => currentZoneName;
        public float CurrentZoneMultiplier => currentSnowMultiplier;
        public bool IsStopped => isStopped;
        public bool HasShield => hasShield;
        public bool UseExternalInput => useExternalInput;

        public void SetExternalInputEnabled(bool enabled)
        {
            useExternalInput = enabled;
            if (!enabled)
            {
                externalLateralInput = 0f;
                externalThrottleInput = 0f;
            }
        }

        public void SetExternalInput(float lateral, float throttle)
        {
            externalLateralInput = Mathf.Clamp(lateral, -1f, 1f);
            externalThrottleInput = Mathf.Clamp(throttle, -1f, 1f);
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            currentDiameter = Mathf.Clamp(initialDiameter, minDiameter, maxDiameter);
            ApplySizeAndMass();
            lastPosition = transform.position;
        }

        private void Update()
        {
            if (invulnerableTimer > 0f)
            {
                invulnerableTimer = Mathf.Max(0f, invulnerableTimer - Time.deltaTime);
            }

            if (boostTimer > 0f)
            {
                boostTimer = Mathf.Max(0f, boostTimer - Time.deltaTime);
                if (boostTimer <= 0f)
                {
                    activeBoostMaxSpeedBonus = 0f;
                }
            }

            if (isStopped)
            {
                lateralInput = 0f;
                throttleInput = 0f;
                return;
            }

            if (useExternalInput)
            {
                lateralInput = externalLateralInput;
                throttleInput = externalThrottleInput;
            }
            else
            {
                ReadInput();
            }
        }

        private void FixedUpdate()
        {
            if (isStopped)
            {
                return;
            }

            ApplyMovementForces();
            UpdateGrowth();

            lastPosition = transform.position;
            isOnSnow = false;
        }

        private void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                lateralInput = 0f;
                throttleInput = 0f;
                return;
            }

            float left = (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) ? 1f : 0f;
            float right = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) ? 1f : 0f;
            lateralInput = right - left;

            float forward = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) ? 1f : 0f;
            float brake = (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) ? 1f : 0f;
            throttleInput = forward - brake;
        }

        private void ApplyMovementForces()
        {
            Vector3 downhillDir = Vector3.ProjectOnPlane(Vector3.forward, groundNormal).normalized;
            if (downhillDir.sqrMagnitude < 0.001f)
            {
                downhillDir = Vector3.forward;
            }

            if (isOnSnow && downhillAssistAcceleration > 0f)
            {
                rb.AddForce(downhillDir * downhillAssistAcceleration, ForceMode.Acceleration);
            }

            if (Mathf.Abs(lateralInput) > 0.01f)
            {
                float currentLateralSpeed = rb.linearVelocity.x;
                bool movingSameWay = Mathf.Sign(currentLateralSpeed) == Mathf.Sign(lateralInput);
                if (!movingSameWay || Mathf.Abs(currentLateralSpeed) < maxLateralSpeed)
                {
                    rb.AddForce(Vector3.right * (lateralInput * lateralAcceleration), ForceMode.Acceleration);
                }
            }

            if (throttleInput > 0.01f)
            {
                rb.AddForce(downhillDir * (throttleInput * accelerateForce), ForceMode.Acceleration);
            }
            else if (throttleInput < -0.01f)
            {
                Vector3 velocity = rb.linearVelocity;
                float forwardSpeed = Vector3.Dot(velocity, downhillDir);
                if (forwardSpeed > 0.25f)
                {
                    rb.AddForce(-downhillDir * (Mathf.Abs(throttleInput) * brakeDeceleration), ForceMode.Acceleration);
                }
            }

            Vector3 clampedVelocity = rb.linearVelocity;
            float effectiveMaxSpeed = maxSpeed + (boostTimer > 0f ? activeBoostMaxSpeedBonus : 0f);
            if (clampedVelocity.magnitude > effectiveMaxSpeed)
            {
                rb.linearVelocity = clampedVelocity.normalized * effectiveMaxSpeed;
            }
        }

        private void UpdateGrowth()
        {
            if (!isOnSnow || currentDiameter >= maxDiameter)
            {
                return;
            }

            if (rb.linearVelocity.magnitude < minSpeedForGrowth)
            {
                return;
            }

            float distanceMoved = Vector3.Distance(transform.position, lastPosition);
            if (distanceMoved <= 0f)
            {
                return;
            }

            float previousDiameter = currentDiameter;
            float deltaDiameter = distanceMoved * growthPerMeter * currentSnowMultiplier;
            currentDiameter = Mathf.Min(maxDiameter, currentDiameter + deltaDiameter);

            if (currentDiameter > previousDiameter)
            {
                float radiusDelta = (currentDiameter - previousDiameter) * 0.5f;
                transform.position += groundNormal * radiusDelta;
                ApplySizeAndMass();
            }
        }

        private void ApplySizeAndMass()
        {
            transform.localScale = Vector3.one * currentDiameter;
            float ratio = currentDiameter / Mathf.Max(0.1f, initialDiameter);
            rb.mass = Mathf.Max(0.2f, baseMass * Mathf.Pow(ratio, massScaleExponent));
        }

        private void UpdateSnowContact(SnowSurface snowSurface, Collision collision)
        {
            isOnSnow = true;
            snowSurface.EvaluateZone(transform.position, out currentZoneName, out currentSnowMultiplier);
            if (collision.contactCount > 0)
            {
                groundNormal = collision.GetContact(0).normal;
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (collision.collider.TryGetComponent(out SnowSurface snowSurface))
            {
                UpdateSnowContact(snowSurface, collision);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isStopped)
            {
                return;
            }

            if (collision.collider.TryGetComponent(out SnowSurface snowSurface))
            {
                UpdateSnowContact(snowSurface, collision);
            }

            Obstacle obstacle = collision.collider.GetComponentInParent<Obstacle>();
            if (obstacle == null || invulnerableTimer > 0f)
            {
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < minImpactSpeed)
            {
                return;
            }

            if (hasShield)
            {
                hasShield = false;
                invulnerableTimer = impactInvulnerabilitySeconds;
                return;
            }

            float shrink = shrinkOnImpact * obstacle.ShrinkMultiplier;
            currentDiameter = Mathf.Max(minDiameter, currentDiameter - shrink);
            ApplySizeAndMass();

            rb.linearVelocity *= Mathf.Clamp01(speedRetentionOnImpact);
            invulnerableTimer = impactInvulnerabilitySeconds;
        }

        public void AddInstantGrowth(float deltaDiameter)
        {
            if (isStopped || deltaDiameter <= 0f || currentDiameter >= maxDiameter)
            {
                return;
            }

            float previousDiameter = currentDiameter;
            currentDiameter = Mathf.Min(maxDiameter, currentDiameter + deltaDiameter);
            if (currentDiameter > previousDiameter)
            {
                float radiusDelta = (currentDiameter - previousDiameter) * 0.5f;
                transform.position += groundNormal * radiusDelta;
                ApplySizeAndMass();
            }
        }

        public void GrantShield()
        {
            if (isStopped)
            {
                return;
            }

            hasShield = true;
        }

        public void ApplyForwardBoost(float speedImpulse, float maxSpeedBonus, float duration)
        {
            if (isStopped || rb == null || speedImpulse <= 0f)
            {
                return;
            }

            Vector3 downhillDir = Vector3.ProjectOnPlane(Vector3.forward, groundNormal).normalized;
            if (downhillDir.sqrMagnitude < 0.001f)
            {
                downhillDir = Vector3.forward;
            }

            boostTimer = Mathf.Max(boostTimer, duration);
            activeBoostMaxSpeedBonus = Mathf.Max(activeBoostMaxSpeedBonus, maxSpeedBonus);

            rb.AddForce(downhillDir * speedImpulse, ForceMode.VelocityChange);

            float effectiveMaxSpeed = maxSpeed + activeBoostMaxSpeedBonus;
            if (rb.linearVelocity.magnitude > effectiveMaxSpeed)
            {
                rb.linearVelocity = rb.linearVelocity.normalized * effectiveMaxSpeed;
            }
        }

        public void ResetStartTransform(Vector3 startPosition)
        {
            transform.position = startPosition;
            transform.rotation = Quaternion.identity;
            lastPosition = startPosition;
            hasShield = false;
            boostTimer = 0f;
            activeBoostMaxSpeedBonus = 0f;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        public void StopAtGoal()
        {
            isStopped = true;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
        }
    }
}
