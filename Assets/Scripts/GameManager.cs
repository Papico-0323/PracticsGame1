using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Manages the time-attack timer, HUD text updates, goal completion state, and R-key restart.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SnowballController snowball;
        [SerializeField] private Text timerText;
        [SerializeField] private Text diameterText;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultText;

        private float elapsedTime;
        private bool isFinished;

        public float ElapsedTime => elapsedTime;
        public bool IsFinished => isFinished;

        public void ConfigureReferences(
            SnowballController snowballController,
            Text timerLabel,
            Text diameterLabel,
            GameObject goalPanel,
            Text goalResultLabel)
        {
            snowball = snowballController;
            timerText = timerLabel;
            diameterText = diameterLabel;
            resultPanel = goalPanel;
            resultText = goalResultLabel;
        }

        private void Start()
        {
            elapsedTime = 0f;
            isFinished = false;

            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }

            UpdateHud();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                RestartCourse();
                return;
            }

            if (!isFinished)
            {
                elapsedTime += Time.deltaTime;
                UpdateHud();
            }
        }

        public void NotifyGoalReached()
        {
            if (isFinished)
            {
                return;
            }

            isFinished = true;

            if (snowball != null)
            {
                snowball.StopAtGoal();
            }

            UpdateHud();

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultText != null)
            {
                float finalDiameter = snowball != null ? snowball.CurrentDiameter : 0f;
                resultText.text = $"GOAL!\nTime: {FormatTime(elapsedTime)}\nFinal Diameter: {finalDiameter:F2} m\n\nPress R to Restart";
            }
        }

        public void RestartCourse()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.buildIndex >= 0)
            {
                SceneManager.LoadScene(activeScene.buildIndex);
            }
            else
            {
                SceneManager.LoadScene(activeScene.name);
            }
        }

        private void UpdateHud()
        {
            if (timerText != null)
            {
                timerText.text = $"TIME: {FormatTime(elapsedTime)}";
            }

            if (diameterText != null && snowball != null)
            {
                diameterText.text = $"DIAMETER: {snowball.CurrentDiameter:F2} m";
            }
        }

        private static string FormatTime(float seconds)
        {
            int minutes = Mathf.FloorToInt(seconds / 60f);
            float remainingSeconds = seconds - minutes * 60f;
            return $"{minutes:00}:{remainingSeconds:00.00}";
        }
    }
}
