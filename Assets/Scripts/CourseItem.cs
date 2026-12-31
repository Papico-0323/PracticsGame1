using UnityEngine;

namespace SnowballTimeAttack
{
    public enum CourseItemType
    {
        SnowPile = 0,
        Shield = 1,
        BoostPad = 2
    }

    /// <summary>
    /// Trigger-based course item (SnowPile, Shield, or BoostPad).
    /// Non-blocking trigger collider so it never obstructs the passable corridor.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CourseItem : MonoBehaviour
    {
        [Header("Item Settings")]
        [SerializeField] private CourseItemType itemType = CourseItemType.SnowPile;
        [SerializeField] private float snowPileGrowthAmount = 0.25f;
        [SerializeField] private float boostSpeedImpulse = 9.0f;
        [SerializeField] private float boostMaxSpeedBonus = 6.0f;
        [SerializeField] private float boostDuration = 1.2f;
        [SerializeField] private float boostRetriggerCooldown = 0.6f;

        [Header("Visual Motion")]
        [SerializeField] private bool spinVisual;
        [SerializeField] private float spinDegreesPerSecond = 90f;

        private bool consumed;
        private float lastTriggerTime = -10f;

        public CourseItemType ItemType => itemType;

        public void Configure(
            CourseItemType type,
            float growthAmount,
            float speedImpulse,
            float maxSpeedBonus,
            float duration,
            bool enableSpin)
        {
            itemType = type;
            snowPileGrowthAmount = Mathf.Max(0f, growthAmount);
            boostSpeedImpulse = Mathf.Max(0f, speedImpulse);
            boostMaxSpeedBonus = Mathf.Max(0f, maxSpeedBonus);
            boostDuration = Mathf.Max(0.1f, duration);
            spinVisual = enableSpin;
        }

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Update()
        {
            if (spinVisual && !consumed)
            {
                transform.Rotate(0f, spinDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (consumed)
            {
                return;
            }

            SnowballController snowball = other.GetComponentInParent<SnowballController>();
            if (snowball == null || snowball.IsStopped)
            {
                return;
            }

            switch (itemType)
            {
                case CourseItemType.SnowPile:
                    consumed = true;
                    snowball.AddInstantGrowth(snowPileGrowthAmount);
                    gameObject.SetActive(false);
                    break;

                case CourseItemType.Shield:
                    consumed = true;
                    snowball.GrantShield();
                    gameObject.SetActive(false);
                    break;

                case CourseItemType.BoostPad:
                    if (Time.time - lastTriggerTime < boostRetriggerCooldown)
                    {
                        return;
                    }
                    lastTriggerTime = Time.time;
                    snowball.ApplyForwardBoost(boostSpeedImpulse, boostMaxSpeedBonus, boostDuration);
                    break;
            }
        }
    }
}
