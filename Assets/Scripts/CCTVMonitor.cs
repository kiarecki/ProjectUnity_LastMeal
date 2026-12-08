using TMPro;
using UnityEngine;

namespace RopuchNightShift
{
    /// <summary>
    /// Interactive security monitor on the counter. Cycles through Counter Cam, Store Aisle Cam,
    /// and Exterior/Forest Edge Cam, rendering onto a RenderTexture and revealing CCTV-only anomaly auras.
    /// </summary>
    public class CCTVMonitor : MonoBehaviour, IInteractable
    {
        [System.Serializable]
        public struct CameraFeed
        {
            public string label;
            public Camera camera;
        }

        [Header("CCTV Setup")]
        [SerializeField] private CameraFeed[] feeds;
        [SerializeField] private Renderer screenRenderer;
        [SerializeField] private TextMeshPro worldCamLabel;
        [SerializeField] private int renderWidth = 1024;
        [SerializeField] private int renderHeight = 768;

        private RenderTexture _rt;
        private int _currentIndex;

        private void Start()
        {
            _rt = new RenderTexture(renderWidth, renderHeight, 16, RenderTextureFormat.ARGB32);
            _rt.name = "Ropuch_CCTV_RT";
            _rt.filterMode = FilterMode.Bilinear;
            _rt.Create();

            if (screenRenderer != null && screenRenderer.material != null)
            {
                Material mat = screenRenderer.material;
                mat.mainTexture = _rt;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _rt);
                if (mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", _rt);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.75f, 0.9f, 0.8f));
                }
            }

            // Ensure MainCamera never sees CCTVOnly layer, while CCTV cameras do
            int cctvLayer = LayerMask.NameToLayer("CCTVOnly");
            if (cctvLayer >= 0 && Camera.main != null)
            {
                Camera.main.cullingMask &= ~(1 << cctvLayer);
            }

            ActivateFeed(0);
        }

        private void OnDestroy()
        {
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
            }
        }

        private void ActivateFeed(int idx)
        {
            if (feeds == null || feeds.Length == 0) return;
            _currentIndex = ((idx % feeds.Length) + feeds.Length) % feeds.Length;

            int cctvLayer = LayerMask.NameToLayer("CCTVOnly");

            for (int i = 0; i < feeds.Length; i++)
            {
                if (feeds[i].camera == null) continue;
                bool active = (i == _currentIndex);
                feeds[i].camera.enabled = active;
                if (active)
                {
                    feeds[i].camera.targetTexture = _rt;
                    if (cctvLayer >= 0)
                    {
                        feeds[i].camera.cullingMask |= (1 << cctvLayer);
                    }
                }
                else
                {
                    feeds[i].camera.targetTexture = null;
                }
            }

            if (worldCamLabel != null)
            {
                worldCamLabel.text = $"● REC  {feeds[_currentIndex].label}";
            }
        }

        public string GetPrompt(PlayerInteraction player)
        {
            string camName = (feeds != null && feeds.Length > 0) ? feeds[_currentIndex].label : "CCTV";
            return $"[E] Przełącz kamerę CCTV ({camName})";
        }

        public void Interact(PlayerInteraction player)
        {
            ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.ClickClip, 0.5f, 0.08f);
            ActivateFeed(_currentIndex + 1);
        }
    }
}
