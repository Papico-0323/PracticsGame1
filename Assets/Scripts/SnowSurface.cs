using UnityEngine;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Marks a collider surface as snow where the snowball can grow while rolling.
    /// </summary>
    public class SnowSurface : MonoBehaviour
    {
        [SerializeField] private float growthMultiplier = 1f;

        public float GrowthMultiplier => Mathf.Max(0f, growthMultiplier);
    }
}
