using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Manages the time-attack timer, snow zone HUD, score/rank calculation,
    /// PlayerPrefs best records, goal completion state, and R-key restart.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        private const string BestScoreKey = "SnowballTimeAttack_BestScore";
        private const string BestTimeKey = "SnowballTimeAttack_BestTime";
        private const string BestDiameterKey = "SnowballTimeAttack_BestDiameter";

        [Header("References")]
        [SerializeField] private SnowballController snowball;
        [SerializeField] private Text timerText;
        [SerializeField] private Text diameterText;
        [SerializeField] private Text zoneText;
        [SerializeField] private Text scoreText;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultText;

        [Header("Scoring")]
        [SerializeField] private float diameterScoreMultiplier = 1000f;
        [SerializeField] private float parTimeSeconds = 25f;
        [SerializeField] private float timeBonusPerSecond = 50f;

        [Header("Rank Thresholds")]
        [SerializeField] private int rankSThreshold = 4100;
        [SerializeField] private int rankAThreshold = 3400;
        [SerializeField] private int rankBThreshold = 2600;

        private float elapsedTime;
        private bool isFinished;

        public float ElapsedTime => elapsedTime;
        public bool IsFinished => isFinished;

        public void ConfigureReferences(
            SnowballController snowballController,
            Text timerLabel,
            Text diameterLabel,
            Text zoneLabel,
            Text scoreLabel,
            GameObject goalPanel,
            Text goalResultLabel)
        {
            snowball = snowballController;
            timerText = timerLabel;
            diameterText = diameterLabel;
            zoneText = zoneLabel;
            scoreText = scoreLabel;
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

            float finalDiameter = snowball != null ? snowball.CurrentDiameter : 0f;
            int finalScore = CalculateScore(finalDiameter, elapsedTime);
            string rank = EvaluateRank(finalScore);

            bool anyNewRecord = UpdateBestRecords(
                finalScore,
                elapsedTime,
                finalDiameter,
                out int bestScore,
                out float bestTime,
                out float bestDiameter);

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultText != null)
            {
                string recordBanner = anyNewRecord ? "  NEW RECORD!" : string.Empty;
                resultText.text =
                    $"GOAL!{recordBanner}\n" +
                    $"RANK: {rank}   |   SCORE: {finalScore}\n" +
                    $"Time: {FormatTime(elapsedTime)}   |   Diameter: {finalDiameter:F2} m\n\n" +
                    $"BEST: Score {bestScore}  /  Time {FormatTime(bestTime)}  /  Max {bestDiameter:F2} m\n" +
                    "Press R to Restart";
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

        public int CalculateScore(float diameter, float timeSeconds)
        {
            float diameterPoints = Mathf.Max(0f, diameter) * diameterScoreMultiplier;
            float timeBonus = Mathf.Max(0f, parTimeSeconds - timeSeconds) * timeBonusPerSecond;
            return Mathf.RoundToInt(diameterPoints + timeBonus);
        }

        public string EvaluateRank(int score)
        {
            if (score >= rankSThreshold)
            {
                return "S";
            }
            if (score >= rankAThreshold)
            {
                return "A";
            }
            if (score >= rankBThreshold)
            {
                return "B";
            }
            return "C";
        }

        private bool UpdateBestRecords(
            int score,
            float timeSeconds,
            float diameter,
            out int bestScore,
            out float bestTime,
            out float bestDiameter)
        {
            bool hasBestScore = PlayerPrefs.HasKey(BestScoreKey);
            bool hasBestTime = PlayerPrefs.HasKey(BestTimeKey);
            bool hasBestDiameter = PlayerPrefs.HasKey(BestDiameterKey);

            bestScore = hasBestScore ? PlayerPrefs.GetInt(BestScoreKey) : 0;
            bestTime = hasBestTime ? PlayerPrefs.GetFloat(BestTimeKey) : float.MaxValue;
            bestDiameter = hasBestDiameter ? PlayerPrefs.GetFloat(BestDiameterKey) : 0f;

            bool updated = false;

            if (!hasBestScore || score > bestScore)
            {
                bestScore = score;
                PlayerPrefs.SetInt(BestScoreKey, bestScore);
                updated = true;
            }

            if (!hasBestTime || timeSeconds < bestTime)
            {
                bestTime = timeSeconds;
                PlayerPrefs.SetFloat(BestTimeKey, bestTime);
                updated = true;
            }

            if (!hasBestDiameter || diameter > bestDiameter)
            {
                bestDiameter = diameter;
                PlayerPrefs.SetFloat(BestDiameterKey, bestDiameter);
                updated = true;
            }

            if (updated)
            {
                PlayerPrefs.Save();
            }

            return updated;
        }

        private void UpdateHud()
        {
            if (timerText != null)
            {
                timerText.text = $"TIME: {FormatTime(elapsedTime)}";
            }

            if (snowball == null)
            {
                return;
            }

            if (diameterText != null)
            {
                diameterText.text = $"DIAMETER: {snowball.CurrentDiameter:F2} m";
            }

            if (zoneText != null)
            {
                zoneText.text = $"{snowball.CurrentZoneName} x{snowball.CurrentZoneMultiplier:F2}";
                if (snowball.CurrentZoneMultiplier >= 1.3f)
                {
                    zoneText.color = Color.white;
                }
                else if (snowball.CurrentZoneMultiplier >= 0.8f)
                {
                    zoneText.color = new Color(0.80f, 0.93f, 1.0f);
                }
                else
                {
                    zoneText.color = new Color(0.45f, 0.85f, 1.0f);
                }
            }

            if (scoreText != null)
            {
                int projectedScore = CalculateScore(snowball.CurrentDiameter, elapsedTime);
                scoreText.text = $"SCORE: {projectedScore}";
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
