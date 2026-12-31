using UnityEngine;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Smoothly follows the snowball and pulls back dynamically as the snowball grows larger.
    /// </summary>
    public class SnowballCameraFollow : MonoBehaviour
    {
        [SerializeField] private SnowballController target;
        [SerializeField] private Vector3 baseOffset = new Vector3(0f, 4.2f, -7.5f);
        [SerializeField] private float extraBackDistancePerDiameter = 2.4f;
        [SerializeField] private float extraHeightPerDiameter = 1.2f;
        [SerializeField] private float positionSmoothSpeed = 7f;
        [SerializeField] private float lookAheadDistance = 5f;
        [SerializeField] private float lookHeightOffset = 0.4f;
        [SerializeField] private float rotationSmoothSpeed = 9f;

        private Vector3 difficultyExtraOffset;

        public void SetTarget(SnowballController snowball)
        {
            target = snowball;
        }

        public void ApplyDifficultyOffset(Vector3 extraOffset)
        {
            difficultyExtraOffset = extraOffset;
        }

        public void SnapToTarget()
        {
            if (target == null)
            {
                return;
            }

            float growthDelta = Mathf.Max(0f, target.CurrentDiameter - target.InitialDiameter);
            Vector3 dynamicOffset = baseOffset + difficultyExtraOffset + new Vector3(
                0f,
                growthDelta * extraHeightPerDiameter,
                -growthDelta * extraBackDistancePerDiameter
            );

            transform.position = target.transform.position + dynamicOffset;
            Vector3 lookTarget = target.transform.position + new Vector3(0f, lookHeightOffset, lookAheadDistance);
            transform.rotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float growthDelta = Mathf.Max(0f, target.CurrentDiameter - target.InitialDiameter);
            Vector3 dynamicOffset = baseOffset + difficultyExtraOffset + new Vector3(
                0f,
                growthDelta * extraHeightPerDiameter,
                -growthDelta * extraBackDistancePerDiameter
            );

            Vector3 desiredPosition = target.transform.position + dynamicOffset;
            float posT = 1f - Mathf.Exp(-positionSmoothSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, posT);

            Vector3 lookTarget = target.transform.position + new Vector3(0f, lookHeightOffset, lookAheadDistance);
            Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
            float rotT = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotT);
        }
    }
}
