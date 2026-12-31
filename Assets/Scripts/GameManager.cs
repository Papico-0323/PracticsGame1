using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SnowballTimeAttack
{
    /// <summary>
    /// Manages difficulty selection (1/2/3), deterministic seed generation, time-attack timer,
    /// snow zone HUD, score/rank calculation, per-difficulty PlayerPrefs best records, and R-key restart.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        private const string BestScoreKeyPrefix = "SnowballTimeAttack_BestScore_";
        private const string BestTimeKeyPrefix = "SnowballTimeAttack_BestTime_";
        private const string BestDiameterKeyPrefix = "SnowballTimeAttack_BestDiameter_";

        private static CourseDifficulty selectedDifficulty = CourseDifficulty.Normal;
        private static int sessionRunCounter;

        [Header("References")]
        [SerializeField] private CourseGenerator courseGenerator;
        [SerializeField] private SnowballController snowball;
        [SerializeField] private Text timerText;
        [SerializeField] private Text diameterText;
        [SerializeField] private Text zoneText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text courseInfoText;
        [SerializeField] private Text shieldText;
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
        private int currentSeed;
        private string currentDifficultyName = "NORMAL";

        public float ElapsedTime => elapsedTime;
        public bool IsFinished => isFinished;
        public CourseDifficulty CurrentDifficulty => selectedDifficulty;
        public int CurrentSeed => currentSeed;

        public void ConfigureReferences(
            CourseGenerator generator,
            SnowballController snowballController,
            Text timerLabel,
            Text diameterLabel,
            Text zoneLabel,
            Text scoreLabel,
            Text courseInfoLabel,
            Text shieldLabel,
            GameObject goalPanel,
            Text goalResultLabel)
        {
            courseGenerator = generator;
            snowball = snowballController;
            timerText = timerLabel;
            diameterText = diameterLabel;
            zoneText = zoneLabel;
            scoreText = scoreLabel;
            courseInfoText = courseInfoLabel;
            shieldText = shieldLabel;
            resultPanel = goalPanel;
            resultText = goalResultLabel;
        }

        private void Awake()
        {
            if (courseGenerator == null)
            {
                courseGenerator = FindFirstObjectByType<CourseGenerator>();
            }

            if (courseGenerator != null)
            {
                currentSeed = courseGenerator.UseFixedSeed ? courseGenerator.FixedSeed : GenerateNextSeed();
                DifficultyPreset preset = courseGenerator.BuildCourse(selectedDifficulty, currentSeed);
                ApplyDifficultyScoring(preset);
            }
            else
            {
                currentDifficultyName = selectedDifficulty.ToString().ToUpperInvariant();
            }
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
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
                {
                    SelectDifficultyAndRestart(CourseDifficulty.Easy);
                    return;
                }
                if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
                {
                    SelectDifficultyAndRestart(CourseDifficulty.Normal);
                    return;
                }
                if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
                {
                    SelectDifficultyAndRestart(CourseDifficulty.Hard);
                    return;
                }
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    RestartCourse();
                    return;
                }
            }

            if (!isFinished)
            {
                elapsedTime += Time.deltaTime;
                UpdateHud();
            }
        }

        public void SelectDifficultyAndRestart(CourseDifficulty difficulty)
        {
            selectedDifficulty = difficulty;
            RestartCourse();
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
                selectedDifficulty,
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
                    $"GOAL! [{currentDifficultyName}]{recordBanner}\n" +
                    $"RANK: {rank}   |   SCORE: {finalScore}\n" +
                    $"Time: {FormatTime(elapsedTime)}   |   Diameter: {finalDiameter:F2} m   |   Seed: {currentSeed}\n\n" +
                    $"BEST ({currentDifficultyName}): Score {bestScore}  /  Time {FormatTime(bestTime)}  /  Max {bestDiameter:F2} m\n" +
                    "Press R to Restart  |  1:Easy  2:Normal  3:Hard";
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

        private void ApplyDifficultyScoring(DifficultyPreset preset)
        {
            currentDifficultyName = string.IsNullOrEmpty(preset.displayName)
                ? preset.difficulty.ToString().ToUpperInvariant()
                : preset.displayName;
            parTimeSeconds = preset.parTimeSeconds;
            rankSThreshold = preset.rankSThreshold;
            rankAThreshold = preset.rankAThreshold;
            rankBThreshold = preset.rankBThreshold;
        }

        private static int GenerateNextSeed()
        {
            sessionRunCounter++;
            unchecked
            {
                int raw = System.Environment.TickCount ^ (sessionRunCounter * 7919) ^ (int)(Time.realtimeSinceStartup * 1000f);
                return (raw & 0x7FFFFFFF) % 900000 + 100000;
            }
        }

        private bool UpdateBestRecords(
            CourseDifficulty difficulty,
            int score,
            float timeSeconds,
            float diameter,
            out int bestScore,
            out float bestTime,
            out float bestDiameter)
        {
            string suffix = difficulty.ToString();
            string scoreKey = BestScoreKeyPrefix + suffix;
            string timeKey = BestTimeKeyPrefix + suffix;
            string diameterKey = BestDiameterKeyPrefix + suffix;

            bool hasBestScore = PlayerPrefs.HasKey(scoreKey);
            bool hasBestTime = PlayerPrefs.HasKey(timeKey);
            bool hasBestDiameter = PlayerPrefs.HasKey(diameterKey);

            bestScore = hasBestScore ? PlayerPrefs.GetInt(scoreKey) : 0;
            bestTime = hasBestTime ? PlayerPrefs.GetFloat(timeKey) : float.MaxValue;
            bestDiameter = hasBestDiameter ? PlayerPrefs.GetFloat(diameterKey) : 0f;

            bool updated = false;

            if (!hasBestScore || score > bestScore)
            {
                bestScore = score;
                PlayerPrefs.SetInt(scoreKey, bestScore);
                updated = true;
            }

            if (!hasBestTime || timeSeconds < bestTime)
            {
                bestTime = timeSeconds;
                PlayerPrefs.SetFloat(timeKey, bestTime);
                updated = true;
            }

            if (!hasBestDiameter || diameter > bestDiameter)
            {
                bestDiameter = diameter;
                PlayerPrefs.SetFloat(diameterKey, bestDiameter);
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

            if (courseInfoText != null)
            {
                courseInfoText.text = $"DIFF: {currentDifficultyName}  |  SEED: {currentSeed}";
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

            if (shieldText != null)
            {
                if (snowball.HasShield)
                {
                    shieldText.text = "SHIELD: READY";
                    shieldText.color = new Color(0.30f, 0.95f, 1.0f);
                }
                else
                {
                    shieldText.text = "SHIELD: NONE";
                    shieldText.color = new Color(0.65f, 0.72f, 0.80f);
                }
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
