using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RopuchNightShift
{
    /// <summary>
    /// Central singleton managing the 00:00 -> 06:00 night shift, FiredMeter, MonsterThreatLevel,
    /// psychological horror escalation at 25% / 50% / 75% thresholds, and end-of-shift outcomes.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Shift Settings")]
        [Tooltip("Real-time seconds for the full 00:00 -> 06:00 shift (4.5 minutes = 270s).")]
        [SerializeField] private float shiftDurationSeconds = 270f;

        [Header("Meters (0 - 100)")]
        [Range(0f, 100f)] public float FiredMeter;
        [Range(0f, 100f)] public float MonsterThreatLevel;

        [Header("Atmosphere & Horror References")]
        [SerializeField] private float baseFogDensity = 0.048f;
        [SerializeField] private float maxFogDensity = 0.145f;
        [SerializeField] private Color baseFogColor = new Color(0.02f, 0.04f, 0.045f);
        [SerializeField] private Color highThreatFogColor = new Color(0.01f, 0.015f, 0.02f);
        [SerializeField] private Transform[] windowKnockPoints;
        [SerializeField] private GameObject[] forestShadowSilhouettes;
        [SerializeField] private GameObject backroomShadowSilhouette;
        [SerializeField] private MonsterEntityAI monsterEntity;

        public GameState CurrentState { get; private set; } = GameState.Playing;
        public float ShiftElapsedSeconds { get; private set; }
        public float ShiftProgress => Mathf.Clamp01(ShiftElapsedSeconds / Mathf.Max(1f, shiftDurationSeconds));
        public float ThreatNormalized => Mathf.Clamp01(MonsterThreatLevel / 100f);
        public bool IsInBackroom { get; private set; }
        public bool HorrorBurstActive => _horrorBurstTimer > 0f;

        // Shift Statistics
        public int CustomersServed { get; private set; }
        public int AnomaliesRejected { get; private set; }
        public int ChoresCompleted { get; private set; }
        public int MistakesMade { get; private set; }

        public void RecordCustomerServed() => CustomersServed++;
        public void RecordAnomalyRejected() => AnomaliesRejected++;
        public void RecordChoreCompleted() => ChoresCompleted++;
        public void RecordMistake() => MistakesMade++;

        public string BuildShiftStatsSummary(bool includePaycheck)
        {
            int pay = Mathf.Max(80, 180 + CustomersServed * 25 + AnomaliesRejected * 35 + ChoresCompleted * 15 - MistakesMade * 20);
            string baseStats =
                $"Godzina zmiany: {GetFormattedClock()} / 06:00\n" +
                $"Obsłużeni klienci: {CustomersServed}   |   Odrzucone anomalie: {AnomaliesRejected}\n" +
                $"Wykonane zadania: {ChoresCompleted}   |   Błędy: {MistakesMade}";
            if (includePaycheck)
            {
                baseStats += $"\n\nWYPŁATA ZA ZMIANĘ: {pay} PLN (premia nocna + dodatki)";
            }
            return baseStats;
        }

        private float _horrorBurstTimer;
        private float _nextHorrorCueTimer = 14f;
        private int _highestThresholdTriggered;
        private string _gameOverReason = "";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            Time.timeScale = 1f;
            CurrentState = GameState.Playing;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = baseFogDensity;
            RenderSettings.fogColor = baseFogColor;

            SetSilhouettesVisible(false, false);

            // Strictly hide Mutant1 at 0% threat so zero monsters are visible at shift start
            if (monsterEntity == null)
            {
                monsterEntity = FindAnyObjectByType<MonsterEntityAI>(FindObjectsInactive.Include);
            }
            SyncMonsterActiveState();

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowToast("Początek zmiany (00:00). Obsługuj klientów i pilnuj porządku. Uważaj na dziwnych gości...", 6f);
            }
        }

        private void Update()
        {
            if (CurrentState != GameState.Playing) return;

            ShiftElapsedSeconds += Time.deltaTime;

            if (_horrorBurstTimer > 0f)
            {
                _horrorBurstTimer -= Time.deltaTime;
            }

            UpdateAtmosphere();
            UpdateHorrorEvents();

            if (ShiftElapsedSeconds >= shiftDurationSeconds)
            {
                TriggerVictory();
            }
        }

        private void UpdateAtmosphere()
        {
            float t = ThreatNormalized;
            float targetFog = Mathf.Lerp(baseFogDensity, maxFogDensity, t);
            if (IsInBackroom) targetFog += 0.025f;

            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, targetFog, Time.deltaTime * 1.5f);
            RenderSettings.fogColor = Color.Lerp(baseFogColor, highThreatFogColor, t);

            if (ProceduralAudioBank.Instance != null)
            {
                ProceduralAudioBank.Instance.UpdateAmbientIntensity(t, IsInBackroom);
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.UpdateShiftClock(GetFormattedClock());
                UIManager.Instance.UpdateMeters(FiredMeter, MonsterThreatLevel, _horrorBurstTimer > 0f);
            }
        }

        private void UpdateHorrorEvents()
        {
            SyncMonsterActiveState();

            // Check threat threshold crossings (1% reveal, 35% close, 70% stalking)
            int tier = MonsterThreatLevel >= 70f ? 3 : (MonsterThreatLevel >= 35f ? 2 : (MonsterThreatLevel > 0f ? 1 : 0));
            if (tier > _highestThresholdTriggered)
            {
                _highestThresholdTriggered = tier;
                OnThreatThresholdReached(tier);
            }

            if (tier == 0 && !IsInBackroom) return;

            _nextHorrorCueTimer -= Time.deltaTime;
            if (_nextHorrorCueTimer <= 0f)
            {
                float minDelay = tier == 3 ? 6f : (tier == 2 ? 10f : 15f);
                float maxDelay = tier == 3 ? 11f : (tier == 2 ? 17f : 24f);
                _nextHorrorCueTimer = Random.Range(minDelay, maxDelay);
                PlayEnvironmentalHorrorCue(tier);
            }
        }

        private void SyncMonsterActiveState()
        {
            if (monsterEntity == null) return;
            bool shouldBeActive = MonsterThreatLevel > 0f || CurrentState == GameState.AttackSequence;
            if (monsterEntity.gameObject.activeSelf != shouldBeActive)
            {
                monsterEntity.gameObject.SetActive(shouldBeActive);
                if (shouldBeActive)
                {
                    monsterEntity.SyncStageImmediate(MonsterThreatLevel);
                }
            }
        }

        private void OnThreatThresholdReached(int tier)
        {
            TriggerHorrorBurst(2.4f);

            if (tier == 1)
            {
                PlayKnockAtWindow();
                UIManager.Instance?.ShowToast("Coś poruszyło się wśród drzew za drogą... Sprawdź KAM 03.", 3.8f);
            }
            else if (tier == 2)
            {
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.BreathingClip, 0.7f);
                UIManager.Instance?.ShowToast("Światła przygasają. Ktoś zagląda przez okno lub stoi na zapleczu...", 4f);
            }
            else if (tier == 3)
            {
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.CrunchHorrorClip, 0.75f);
                UIManager.Instance?.ShowToast("Ono jest tuż przy drzwiach zaplecza. Jeszcze jeden błąd i po tobie.", 4.5f);
            }
        }

        private void PlayEnvironmentalHorrorCue(int tier)
        {
            if (ProceduralAudioBank.Instance == null) return;

            float roll = Random.value;
            if (roll < 0.45f)
            {
                PlayKnockAtWindow();
            }
            else if (roll < 0.8f)
            {
                ProceduralAudioBank.Instance.PlayOneShot(ProceduralAudioBank.Instance.BreathingClip, 0.4f + tier * 0.15f);
            }
            else
            {
                TriggerHorrorBurst(1.2f);
                ProceduralAudioBank.Instance.PlayOneShot(ProceduralAudioBank.Instance.AlertBeepClip, 0.3f);
            }
        }

        private void PlayKnockAtWindow()
        {
            if (ProceduralAudioBank.Instance == null) return;
            if (windowKnockPoints != null && windowKnockPoints.Length > 0)
            {
                Transform pt = windowKnockPoints[Random.Range(0, windowKnockPoints.Length)];
                if (pt != null)
                {
                    ProceduralAudioBank.Instance.PlayAtPoint(ProceduralAudioBank.Instance.WindowKnockClip, pt.position, 0.9f);
                    return;
                }
            }
            ProceduralAudioBank.Instance.PlayOneShot(ProceduralAudioBank.Instance.WindowKnockClip, 0.75f);
        }

        private void SetSilhouettesVisible(bool forestVisible, bool backroomVisible)
        {
            if (forestShadowSilhouettes != null)
            {
                foreach (GameObject go in forestShadowSilhouettes)
                {
                    if (go != null) go.SetActive(forestVisible);
                }
            }
            if (backroomShadowSilhouette != null)
            {
                backroomShadowSilhouette.SetActive(backroomVisible);
            }
        }

        public void SetInBackroom(bool inside)
        {
            IsInBackroom = inside;
        }

        public void TriggerHorrorBurst(float duration)
        {
            _horrorBurstTimer = Mathf.Max(_horrorBurstTimer, duration);
        }

        public void AddFired(float amount, string reason = "")
        {
            if (CurrentState != GameState.Playing) return;

            FiredMeter = Mathf.Clamp(FiredMeter + amount, 0f, 100f);
            if (!string.IsNullOrEmpty(reason) && amount >= 5f)
            {
                UIManager.Instance?.ShowToast($"Ostrzeżenie kierownika: {reason}", 3.5f);
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.AlertBeepClip, 0.45f);
            }

            if (FiredMeter >= 100f)
            {
                _gameOverReason = string.IsNullOrEmpty(reason) ? "Zaniedbałeś obowiązki i straciłeś klientów." : reason;
                TriggerGameOverFired();
            }
        }

        public void ReduceFired(float amount)
        {
            if (CurrentState != GameState.Playing) return;
            FiredMeter = Mathf.Clamp(FiredMeter - amount, 0f, 100f);
        }

        public void AddThreat(float amount, string reason = "")
        {
            if (CurrentState != GameState.Playing) return;

            MonsterThreatLevel = Mathf.Clamp(MonsterThreatLevel + amount, 0f, 100f);
            SyncMonsterActiveState();
            TriggerHorrorBurst(2.2f);
            if (!string.IsNullOrEmpty(reason))
            {
                UIManager.Instance?.ShowToast(reason, 4f);
            }

            if (MonsterThreatLevel >= 100f)
            {
                TriggerGameOverMonster();
            }
        }

        public void ReduceThreat(float amount)
        {
            if (CurrentState != GameState.Playing) return;
            MonsterThreatLevel = Mathf.Clamp(MonsterThreatLevel - amount, 0f, 100f);
            SyncMonsterActiveState();
        }

        private void TriggerGameOverFired()
        {
            if (CurrentState != GameState.Playing) return;
            CurrentState = GameState.GameOver_Fired;
            var fpc = FindFirstObjectByType<FirstPersonController>();
            if (fpc != null) fpc.SetControlLocked(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UIManager.Instance?.ShowEndScreen(GameState.GameOver_Fired, _gameOverReason, BuildShiftStatsSummary(false));
        }

        private void TriggerGameOverMonster()
        {
            if (CurrentState != GameState.Playing) return;
            CurrentState = GameState.AttackSequence;

            if (monsterEntity == null)
            {
                monsterEntity = FindAnyObjectByType<MonsterEntityAI>(FindObjectsInactive.Include);
            }

            if (monsterEntity != null)
            {
                monsterEntity.gameObject.SetActive(true);
                monsterEntity.BeginAttackSequence();
            }
            else if (MonsterEntityAI.Instance != null)
            {
                MonsterEntityAI.Instance.gameObject.SetActive(true);
                MonsterEntityAI.Instance.BeginAttackSequence();
            }
            else
            {
                CompleteMonsterAttackToPoliceReport();
            }
        }

        public void CompleteMonsterAttackToPoliceReport()
        {
            CurrentState = GameState.GameOver_Monster;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UIManager.Instance?.ShowEndScreen(
                GameState.GameOver_Monster,
                "06:15 AM — Policja znalazła nocną zmianę sklepu Ropuch opuszczoną. Ślady krwi prowadzą w głąb lasu...",
                BuildShiftStatsSummary(false));
        }

        private void TriggerVictory()
        {
            if (CurrentState != GameState.Playing) return;
            CurrentState = GameState.Victory;
            var fpc = FindFirstObjectByType<FirstPersonController>();
            if (fpc != null) fpc.SetControlLocked(true);
            AudioClip vicClip = ProceduralAudioBank.Instance != null && ProceduralAudioBank.Instance.MorningChimeClip != null
                ? ProceduralAudioBank.Instance.MorningChimeClip
                : ProceduralAudioBank.Instance?.DoorChimeClip;
            ProceduralAudioBank.Instance?.PlayOneShot(vicClip, 0.75f, 0f);
            StartCoroutine(MorningDaylightTransitionRoutine());
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UIManager.Instance?.ShowEndScreen(
                GameState.Victory,
                "Wybiła 06:00. Przetrwałeś nocną zmianę w Ropuchu. Pierwsze światło dnia rozprasza mgłę nad lasem.",
                BuildShiftStatsSummary(true));
        }

        private IEnumerator MorningDaylightTransitionRoutine()
        {
            Light sun = null;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (l.type == LightType.Directional)
                {
                    sun = l;
                    break;
                }
            }

            Color startFog = RenderSettings.fogColor;
            float startDensity = RenderSettings.fogDensity;
            Color startAmbient = RenderSettings.ambientLight;
            float startSunIntensity = sun != null ? sun.intensity : 0.07f;
            Color startSunColor = sun != null ? sun.color : Color.blue;

            Color morningFog = new Color(0.62f, 0.70f, 0.78f);
            Color morningAmbient = new Color(0.45f, 0.48f, 0.54f);
            Color morningSun = new Color(1.0f, 0.88f, 0.72f);

            float elapsed = 0f;
            const float dur = 2.2f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / dur);
                RenderSettings.fogColor = Color.Lerp(startFog, morningFog, t);
                RenderSettings.fogDensity = Mathf.Lerp(startDensity, 0.014f, t);
                RenderSettings.ambientLight = Color.Lerp(startAmbient, morningAmbient, t);
                if (sun != null)
                {
                    sun.intensity = Mathf.Lerp(startSunIntensity, 1.35f, t);
                    sun.color = Color.Lerp(startSunColor, morningSun, t);
                }
                yield return null;
            }
        }

        public string GetFormattedClock()
        {
            float totalMinutes = ShiftProgress * 360f; // 6 hours * 60 minutes
            int hours = Mathf.FloorToInt(totalMinutes / 60f);
            int mins = Mathf.FloorToInt(totalMinutes % 60f);
            return $"{hours:00}:{mins:00}";
        }

        public void RestartShift()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
