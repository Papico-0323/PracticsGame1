using UnityEngine;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Marks a collider surface as snow where the snowball can grow while rolling,
    /// with lateral depth zones (deep center, normal middle, thin ice edges).
    /// </summary>
    public class SnowSurface : MonoBehaviour
    {
        [Header("Base Multiplier")]
        [SerializeField] private float growthMultiplier = 1f;

        [Header("Lateral Depth Zones (Distance from Center in Meters)")]
        [SerializeField] private bool useDepthZones = true;
        [SerializeField] private float deepSnowHalfWidth = 4.0f;
        [SerializeField] private float normalSnowHalfWidth = 8.0f;

        [Header("Zone Growth Multipliers")]
        [SerializeField] private float deepSnowMultiplier = 1.6f;
        [SerializeField] private float normalSnowMultiplier = 1.0f;
        [SerializeField] private float thinIceMultiplier = 0.35f;

        [Header("Zone Display Names")]
        [SerializeField] private string deepSnowZoneName = "DEEP SNOW";
        [SerializeField] private string normalSnowZoneName = "NORMAL SNOW";
        [SerializeField] private string thinIceZoneName = "THIN ICE";

        public float GrowthMultiplier => Mathf.Max(0f, growthMultiplier);
        public float DeepSnowHalfWidth => Mathf.Max(0f, deepSnowHalfWidth);
        public float NormalSnowHalfWidth => Mathf.Max(DeepSnowHalfWidth, normalSnowHalfWidth);
        public float DeepSnowMultiplier => Mathf.Max(0f, deepSnowMultiplier);
        public float NormalSnowMultiplier => Mathf.Max(0f, normalSnowMultiplier);
        public float ThinIceMultiplier => Mathf.Max(0f, thinIceMultiplier);

        public void EvaluateZone(Vector3 worldPosition, out string zoneName, out float effectiveMultiplier)
        {
            if (!useDepthZones)
            {
                zoneName = normalSnowZoneName;
                effectiveMultiplier = GrowthMultiplier;
                return;
            }

            float lateralDistance = Mathf.Abs(Vector3.Dot(worldPosition - transform.position, transform.right));
            if (lateralDistance <= DeepSnowHalfWidth)
            {
                zoneName = deepSnowZoneName;
                effectiveMultiplier = GrowthMultiplier * DeepSnowMultiplier;
            }
            else if (lateralDistance <= NormalSnowHalfWidth)
            {
                zoneName = normalSnowZoneName;
                effectiveMultiplier = GrowthMultiplier * NormalSnowMultiplier;
            }
            else
            {
                zoneName = thinIceZoneName;
                effectiveMultiplier = GrowthMultiplier * ThinIceMultiplier;
            }
        }
    }
}
