using UnityEngine;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Trigger zone at the end of the slope that notifies the GameManager when the snowball crosses the goal.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class GoalZone : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;

        private bool goalTriggered;

        public void SetGameManager(GameManager manager)
        {
            gameManager = manager;
        }

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (goalTriggered)
            {
                return;
            }

            if (other.GetComponentInParent<SnowballController>() == null)
            {
                return;
            }

            goalTriggered = true;

            if (gameManager == null)
            {
                gameManager = FindFirstObjectByType<GameManager>();
            }

            if (gameManager != null)
            {
                gameManager.NotifyGoalReached();
            }
        }
    }
}
