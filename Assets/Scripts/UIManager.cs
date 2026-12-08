using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RopuchNightShift
{
    /// <summary>
    /// Retro VHS / convenience store HUD: shift clock, subtle boss warning indicator,
    /// contextual interaction prompt, customer dialogue box, horror static vignette,
    /// and end-of-shift screens with Restart button.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("HUD Elements")]
        [SerializeField] private TextMeshProUGUI clockText;
        [SerializeField] private Image firedFillBar;
        [SerializeField] private TextMeshProUGUI firedWarningText;
        [SerializeField] private TextMeshProUGUI choresText;
        [SerializeField] private TextMeshProUGUI heldItemText;
        [SerializeField] private TextMeshProUGUI promptText;
        [SerializeField] private Image crosshairImage;

        [Header("Dialogue & Toast")]
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private TextMeshProUGUI dialogueSpeakerText;
        [SerializeField] private TextMeshProUGUI dialogueBodyText;
        [SerializeField] private TextMeshProUGUI toastText;

        [Header("Horror Overlay")]
        [SerializeField] private Image horrorVignetteImage;
        [SerializeField] private RawImage staticNoiseOverlay;
        [SerializeField] private Image blackFadeOverlay;

        [Header("End-of-Shift Panels")]
        [SerializeField] private GameObject firedEndPanel;
        [SerializeField] private TextMeshProUGUI firedReasonText;
        [SerializeField] private TextMeshProUGUI firedStatsText;
        [SerializeField] private GameObject monsterEndPanel;
        [SerializeField] private TextMeshProUGUI monsterReportText;
        [SerializeField] private TextMeshProUGUI monsterStatsText;
        [SerializeField] private GameObject victoryEndPanel;
        [SerializeField] private TextMeshProUGUI victorySummaryText;
        [SerializeField] private TextMeshProUGUI victoryStatsText;

        private float _toastTimer;
        private Texture2D _noiseTex;
        private string _activeDialogueRaw = "";
        private bool _activeDialogueGlitch;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            GenerateNoiseTexture();
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
            if (firedEndPanel != null) firedEndPanel.SetActive(false);
            if (monsterEndPanel != null) monsterEndPanel.SetActive(false);
            if (victoryEndPanel != null) victoryEndPanel.SetActive(false);
            if (toastText != null) toastText.text = "";
            EnsureBlackFadeOverlay();
            if (blackFadeOverlay != null)
            {
                Color bc = blackFadeOverlay.color;
                bc.a = 0f;
                blackFadeOverlay.color = bc;
                blackFadeOverlay.gameObject.SetActive(false);
            }
        }

        private void EnsureBlackFadeOverlay()
        {
            if (blackFadeOverlay != null) return;
            GameObject go = new GameObject("BlackFadeOverlay");
            go.transform.SetParent(transform, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            blackFadeOverlay = go.AddComponent<Image>();
            blackFadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            blackFadeOverlay.raycastTarget = false;
            // Place behind end panels if possible
            if (firedEndPanel != null)
            {
                go.transform.SetSiblingIndex(Mathf.Max(0, firedEndPanel.transform.GetSiblingIndex()));
            }
        }

        /// <summary>
        /// Drives red vignette and progressive VHS static noise during the 2.5s Mutant attack sequence.
        /// </summary>
        public void SetAttackSequenceOverlay(float progress)
        {
            float t = Mathf.Clamp01(progress);
            if (horrorVignetteImage != null)
            {
                float pulse = Mathf.Abs(Mathf.Sin(Time.time * 22f)) * 0.22f;
                horrorVignetteImage.color = new Color(0.55f, 0.02f, 0.02f, Mathf.Clamp01(0.32f + t * 0.55f + pulse));
            }
            if (staticNoiseOverlay != null)
            {
                staticNoiseOverlay.gameObject.SetActive(true);
                Color sc = staticNoiseOverlay.color;
                sc.a = Mathf.Lerp(0.18f, 0.88f, t * t);
                staticNoiseOverlay.color = sc;
            }
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f && toastText != null)
                {
                    toastText.text = "";
                }
            }

            // Animate static UV offset & subtle glitch text if Mimic is speaking
            if (staticNoiseOverlay != null && staticNoiseOverlay.gameObject.activeSelf)
            {
                staticNoiseOverlay.uvRect = new Rect(Random.value, Random.value, 1.5f, 1.5f);
            }

            if (_activeDialogueGlitch && dialoguePanel != null && dialoguePanel.activeSelf && dialogueBodyText != null)
            {
                if (Random.value < 0.08f)
                {
                    dialogueBodyText.text = CorruptString(_activeDialogueRaw, 0.14f);
                }
                else if (Random.value < 0.25f)
                {
                    dialogueBodyText.text = _activeDialogueRaw;
                }
            }
        }

        public void UpdateShiftClock(string clockStr)
        {
            if (clockText != null)
            {
                clockText.text = $"ROPUCH // {clockStr}";
            }
        }

        public void UpdateMeters(float firedMeter, float threatLevel, bool horrorBurst)
        {
            if (firedFillBar != null)
            {
                firedFillBar.fillAmount = Mathf.Clamp01(firedMeter / 100f);
                firedFillBar.color = Color.Lerp(new Color(0.85f, 0.65f, 0.15f), new Color(0.9f, 0.15f, 0.15f), firedMeter / 100f);
            }

            if (firedWarningText != null)
            {
                firedWarningText.text = firedMeter >= 70f
                    ? $"UWAGA SZEFA: {Mathf.RoundToInt(firedMeter)}% (RYZYKO ZWOLNIENIA!)"
                    : $"Niezadowolenie szefa: {Mathf.RoundToInt(firedMeter)}%";
            }

            float t = Mathf.Clamp01(threatLevel / 100f);
            if (horrorVignetteImage != null)
            {
                float pulse = horrorBurst ? 0.45f : (Mathf.Sin(Time.time * 3.5f) * 0.05f + 0.05f) * t;
                Color c = horrorVignetteImage.color;
                c.a = Mathf.Clamp01(t * 0.52f + pulse);
                horrorVignetteImage.color = c;
            }

            if (staticNoiseOverlay != null)
            {
                // Keep main view razor-sharp during normal play; only show subtle fine grain during horror bursts or high threat (>55%)
                float alpha = horrorBurst ? 0.14f : Mathf.Max(0f, (t - 0.55f) * 0.14f);
                staticNoiseOverlay.gameObject.SetActive(alpha > 0.01f);
                Color sc = staticNoiseOverlay.color;
                sc.a = alpha;
                staticNoiseOverlay.color = sc;
            }
        }

        public void UpdateChoresStatus(int activeChores, string nextHint)
        {
            if (choresText == null) return;
            if (activeChores <= 0)
            {
                choresText.text = "Sklep czysty • Pilnuj kasy";
                choresText.color = new Color(0.65f, 0.92f, 0.72f);
            }
            else
            {
                choresText.text = $"Zadania ({activeChores}): {nextHint}";
                choresText.color = new Color(0.98f, 0.78f, 0.35f);
            }
        }

        public void UpdateHeldItem(CarriedItemType item)
        {
            if (heldItemText != null)
            {
                heldItemText.text = $"W rękach: {ItemHelper.GetPolishName(item)}";
            }
        }

        public void SetInteractionPrompt(string prompt, bool hasTarget)
        {
            if (promptText != null)
            {
                promptText.text = prompt;
            }
            if (crosshairImage != null)
            {
                crosshairImage.color = hasTarget ? new Color(0.35f, 1f, 0.55f, 0.95f) : new Color(1f, 1f, 1f, 0.55f);
                crosshairImage.transform.localScale = hasTarget ? Vector3.one * 1.45f : Vector3.one;
            }
        }

        public void ShowCustomerDialogue(string speaker, string line, bool isGlitched)
        {
            if (dialoguePanel == null) return;
            dialoguePanel.SetActive(true);
            _activeDialogueRaw = line;
            _activeDialogueGlitch = isGlitched;
            if (dialogueSpeakerText != null) dialogueSpeakerText.text = speaker;
            if (dialogueBodyText != null) dialogueBodyText.text = line;
        }

        public void HideCustomerDialogue()
        {
            _activeDialogueGlitch = false;
            _activeDialogueRaw = "";
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
        }

        public void ShowToast(string message, float duration = 3f)
        {
            if (toastText == null) return;
            toastText.text = message;
            _toastTimer = duration;
        }

        public void ShowEndScreen(GameState state, string reason, string statsSummary = "")
        {
            HideCustomerDialogue();
            SetInteractionPrompt("", false);

            if (state == GameState.GameOver_Fired && firedEndPanel != null)
            {
                StartCoroutine(FadeAndShowPanelRoutine(firedEndPanel, firedReasonText, firedStatsText, reason, statsSummary, 0.65f, false));
            }
            else if (state == GameState.GameOver_Monster && monsterEndPanel != null)
            {
                StartCoroutine(PostAttackFadeToPoliceReportRoutine(reason, statsSummary));
            }
            else if (state == GameState.Victory && victoryEndPanel != null)
            {
                StartCoroutine(FadeAndShowPanelRoutine(victoryEndPanel, victorySummaryText, victoryStatsText, reason, statsSummary, 1.4f, false));
            }
        }

        private IEnumerator PostAttackFadeToPoliceReportRoutine(string reportLine, string statsSummary)
        {
            EnsureBlackFadeOverlay();
            if (blackFadeOverlay != null)
            {
                blackFadeOverlay.gameObject.SetActive(true);
                blackFadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            }

            // Play muffled crunching audio as vision fades to black
            AudioClip crunchClip = ProceduralAudioBank.Instance != null && ProceduralAudioBank.Instance.MuffledCrunchClip != null
                ? ProceduralAudioBank.Instance.MuffledCrunchClip
                : ProceduralAudioBank.Instance?.CrunchHorrorClip;
            ProceduralAudioBank.Instance?.PlayOneShot(crunchClip, 0.85f, 0.04f);

            float elapsed = 0f;
            const float fadeDur = 0.75f;
            while (elapsed < fadeDur)
            {
                elapsed += Time.deltaTime;
                float a = Mathf.Clamp01(elapsed / fadeDur);
                if (blackFadeOverlay != null) blackFadeOverlay.color = new Color(0f, 0f, 0f, a);
                yield return null;
            }

            if (staticNoiseOverlay != null) staticNoiseOverlay.gameObject.SetActive(false);
            if (horrorVignetteImage != null) horrorVignetteImage.color = new Color(0.15f, 0f, 0f, 0f);

            yield return new WaitForSeconds(1.05f);

            if (monsterReportText != null) monsterReportText.text = reportLine;
            if (monsterStatsText != null) monsterStatsText.text = statsSummary;
            ShowPanelWithCanvasGroupFade(monsterEndPanel);
        }

        private IEnumerator FadeAndShowPanelRoutine(GameObject panel, TextMeshProUGUI mainText, TextMeshProUGUI statsText,
            string mainCopy, string statsCopy, float delayBeforePanel, bool fadeBlackFirst)
        {
            if (fadeBlackFirst)
            {
                EnsureBlackFadeOverlay();
                if (blackFadeOverlay != null)
                {
                    blackFadeOverlay.gameObject.SetActive(true);
                    float e = 0f;
                    while (e < 0.5f)
                    {
                        e += Time.deltaTime;
                        blackFadeOverlay.color = new Color(0f, 0f, 0f, Mathf.Clamp01(e / 0.5f));
                        yield return null;
                    }
                }
            }
            else if (delayBeforePanel > 0f)
            {
                yield return new WaitForSeconds(delayBeforePanel);
            }

            if (mainText != null && !string.IsNullOrEmpty(mainCopy)) mainText.text = mainCopy;
            if (statsText != null && !string.IsNullOrEmpty(statsCopy)) statsText.text = statsCopy;
            ShowPanelWithCanvasGroupFade(panel);
        }

        private void ShowPanelWithCanvasGroupFade(GameObject panel)
        {
            if (panel == null) return;
            panel.SetActive(true);
            CanvasGroup cg = panel.GetComponent<CanvasGroup>();
            if (cg == null) cg = panel.AddComponent<CanvasGroup>();
            StartCoroutine(FadeCanvasGroupRoutine(cg, 0.7f));
        }

        private IEnumerator FadeCanvasGroupRoutine(CanvasGroup cg, float duration)
        {
            cg.alpha = 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                cg.alpha = Mathf.Clamp01(elapsed / duration);
                yield return null;
            }
            cg.alpha = 1f;
        }

        public void OnRestartClicked()
        {
            GameManager.Instance?.RestartShift();
        }

        private void GenerateNoiseTexture()
        {
            const int res = 512;
            _noiseTex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            _noiseTex.filterMode = FilterMode.Bilinear;
            _noiseTex.wrapMode = TextureWrapMode.Repeat;
            Color32[] pixels = new Color32[res * res];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)Random.Range(0, 256);
                pixels[i] = new Color32(v, v, v, 255);
            }
            _noiseTex.SetPixels32(pixels);
            _noiseTex.Apply();

            if (staticNoiseOverlay != null)
            {
                staticNoiseOverlay.texture = _noiseTex;
            }
        }

        private string CorruptString(string src, float rate)
        {
            if (string.IsNullOrEmpty(src)) return src;
            char[] glitchChars = { '#', '%', '?', '_', 'Ł', 'Ż', '█', '/' };
            char[] chars = src.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] != ' ' && Random.value < rate)
                {
                    chars[i] = glitchChars[Random.Range(0, glitchChars.Length)];
                }
            }
            return new string(chars);
        }
    }
}
