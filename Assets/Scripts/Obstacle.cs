using UnityEngine;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Marks an obstacle (tree, rock, etc.) that shrinks and slows the snowball on strong impact.
    /// </summary>
    public class Obstacle : MonoBehaviour
    {
        [SerializeField] private float shrinkMultiplier = 1f;

        public float ShrinkMultiplier => Mathf.Max(0f, shrinkMultiplier);
    }
}
