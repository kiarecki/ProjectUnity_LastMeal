using UnityEngine;
using UnityEngine.AI;

namespace RopuchNightShift
{
    /// <summary>
    /// Interactive hinged door with solid collision, smooth Quaternion.Slerp rotation,
    /// subtle creaking audio, NavMeshObstacle carving control, and optional NPC/Monster auto-open.
    /// </summary>
    public class InteractiveDoor : MonoBehaviour, IInteractable
    {
        [Header("Hinge & Rotation")]
        [SerializeField] private Transform hingeTransform;
        [SerializeField] private float openAngle = 90f;
        [SerializeField] private float openSpeed = 4.5f;
        [SerializeField] private bool startOpen = false;

        [Header("Navigation & Entity Access")]
        [SerializeField] private NavMeshObstacle navObstacle;
        [SerializeField] private bool carveNavMeshWhenClosed = true;
        [SerializeField] private bool allowEntityAutoOpen = true;
        [SerializeField] private float entityDetectRadius = 2.2f;
        [SerializeField] private float autoCloseDelay = 2.6f;

        [Header("Audio")]
        [SerializeField] private float creakVolume = 0.55f;

        private Quaternion _closedLocalRot;
        private Quaternion _openLocalRot;
        private bool _isOpen;
        private bool _openedByEntity;
        private float _autoCloseTimer;
        private float _entityCheckTimer;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (hingeTransform == null) hingeTransform = transform;
            if (navObstacle == null) navObstacle = GetComponentInChildren<NavMeshObstacle>();

            _closedLocalRot = hingeTransform.localRotation;
            _openLocalRot = _closedLocalRot * Quaternion.Euler(0f, openAngle, 0f);

            _isOpen = startOpen;
            hingeTransform.localRotation = _isOpen ? _openLocalRot : _closedLocalRot;
            SyncNavMeshObstacle();
        }

        private void Update()
        {
            Quaternion targetRot = _isOpen ? _openLocalRot : _closedLocalRot;
            if (Quaternion.Angle(hingeTransform.localRotation, targetRot) > 0.15f)
            {
                hingeTransform.localRotation = Quaternion.Slerp(
                    hingeTransform.localRotation,
                    targetRot,
                    Time.deltaTime * openSpeed);
            }
            else
            {
                hingeTransform.localRotation = targetRot;
            }

            if (allowEntityAutoOpen)
            {
                _entityCheckTimer -= Time.deltaTime;
                if (_entityCheckTimer <= 0f)
                {
                    _entityCheckTimer = 0.25f;
                    CheckNearbyEntities();
                }

                if (_openedByEntity && _isOpen)
                {
                    _autoCloseTimer -= Time.deltaTime;
                    if (_autoCloseTimer <= 0f && !IsEntityNearby())
                    {
                        _openedByEntity = false;
                        SetOpen(false, playAudio: true);
                    }
                }
            }
        }

        private void CheckNearbyEntities()
        {
            if (IsEntityNearby())
            {
                if (!_isOpen)
                {
                    _openedByEntity = true;
                    SetOpen(true, playAudio: true);
                }
                if (_openedByEntity)
                {
                    _autoCloseTimer = autoCloseDelay;
                }
            }
        }

        private bool IsEntityNearby()
        {
            Vector3 center = transform.position;
            Collider[] hits = Physics.OverlapSphere(center, entityDetectRadius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null) continue;
                if (hits[i].GetComponentInParent<CustomerAI>() != null ||
                    hits[i].GetComponentInParent<MonsterEntityAI>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        public string GetPrompt(PlayerInteraction player)
        {
            return _isOpen ? "[E] Zamknij drzwi" : "[E] Otwórz drzwi";
        }

        public void Interact(PlayerInteraction player)
        {
            _openedByEntity = false;
            SetOpen(!_isOpen, playAudio: true);
        }

        public void SetOpen(bool open, bool playAudio = true)
        {
            if (_isOpen == open) return;
            _isOpen = open;
            SyncNavMeshObstacle();

            if (playAudio && ProceduralAudioBank.Instance != null)
            {
                AudioClip clip = ProceduralAudioBank.Instance.DoorCreakClip != null
                    ? ProceduralAudioBank.Instance.DoorCreakClip
                    : ProceduralAudioBank.Instance.ClickClip;
                ProceduralAudioBank.Instance.PlayAtPoint(clip, hingeTransform.position, creakVolume);
            }
        }

        /// <summary>
        /// Forces the door open (e.g. when the Mutant bursts through the backroom door).
        /// </summary>
        public void ForceBurstOpen()
        {
            _openedByEntity = false;
            openSpeed = Mathf.Max(openSpeed, 9.5f);
            SetOpen(true, playAudio: true);
        }

        private void SyncNavMeshObstacle()
        {
            if (navObstacle == null) return;
            if (!carveNavMeshWhenClosed)
            {
                navObstacle.enabled = false;
                return;
            }
            navObstacle.carving = true;
            navObstacle.enabled = !_isOpen;
        }
    }
}
