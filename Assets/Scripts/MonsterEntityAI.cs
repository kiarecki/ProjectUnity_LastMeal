using System.Collections;
using UnityEngine;

namespace RopuchNightShift
{
    /// <summary>
    /// 4-Stage stalking AI for the Mutant1 monster asset linked to MonsterThreatLevel (0-100%),
    /// plus the visceral 100% physical charge, door burst, camera grab, and attack sequence.
    /// </summary>
    public class MonsterEntityAI : MonoBehaviour
    {
        public static MonsterEntityAI Instance { get; private set; }

        [Header("Stage Waypoints")]
        [SerializeField] private Transform stage1ForestPoint;
        [SerializeField] private Transform stage2WindowPoint;
        [SerializeField] private Transform stage3BackroomPoint;
        [SerializeField] private Transform stage4DoorwayPoint;
        [SerializeField] private Transform stage4CounterShadowPoint;

        [Header("Scene References")]
        [SerializeField] private InteractiveDoor backroomDoor;
        [SerializeField] private Transform headFocusAnchor;

        [Header("Flashlight Repel (Stage 2)")]
        [SerializeField] private float flashlightRepelDuration = 2.0f;
        [SerializeField] private float flashlightMaxRange = 16f;
        [SerializeField] private float flashlightHalfAngleDeg = 22f;
        [SerializeField] private float retreatDuration = 14f;

        [Header("Movement & Attack")]
        [SerializeField] private float stalkMoveSpeed = 1.85f;
        [SerializeField] private float chargeSprintSpeed = 5.8f;
        [SerializeField] private float attackSequenceDuration = 2.5f;

        private Animator _animator;
        private AudioSource _breathingSource;
        private FirstPersonController _player;

        private int _currentStage = 0;
        private float _flashlightExposure;
        private float _retreatTimer;
        private float _stage4StalkProgress;
        private float _breathCooldown;
        private bool _attackRunning;
        private Vector3 _targetPosition;
        private Quaternion _targetRotation;

        private static readonly int AnimSpeedHash = Animator.StringToHash("Speed");
        private static readonly int AnimAttackHash = Animator.StringToHash("Attack");
        private static readonly int AnimRoarHash = Animator.StringToHash("Roar");

        public int CurrentStage => _currentStage;
        public bool IsAttacking => _attackRunning;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
            }

            _breathingSource = GetComponent<AudioSource>();
            if (_breathingSource == null)
            {
                _breathingSource = gameObject.AddComponent<AudioSource>();
            }
            _breathingSource.spatialBlend = 1f;
            _breathingSource.minDistance = 2f;
            _breathingSource.maxDistance = 14f;
            _breathingSource.rolloffMode = AudioRolloffMode.Linear;
            _breathingSource.playOnAwake = false;
            _breathingSource.loop = false;
        }

        private void Start()
        {
            _player = FindAnyObjectByType<FirstPersonController>();
            EnsureFallbackPositions();
            if (GameManager.Instance != null && GameManager.Instance.MonsterThreatLevel <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }
            SyncStageImmediate(GameManager.Instance != null ? GameManager.Instance.MonsterThreatLevel : 1f);
        }

        public void SyncStageImmediate(float threat)
        {
            if (threat <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }
            int stage = ComputeStageForThreat(threat);
            _currentStage = -1;
            TransitionToStage(stage);
        }

        private int ComputeStageForThreat(float threat)
        {
            if (threat <= 0f) return 0;
            if (threat >= 70f) return 4; // 70-99%: Stalks near backroom doorway as lights flicker violently
            if (threat >= 52f) return 3; // 52-69%: Dark backroom hallway / freezer doorway (KAM 04)
            if (threat >= 35f) return 2; // 35-51%: Outside store window peering in (flashlight repellable)
            return 1;                    // 1-34%: Distant treeline silhouette visible on KAM 03
        }

        private void EnsureFallbackPositions()
        {
            if (backroomDoor == null)
            {
                GameObject bd = GameObject.Find("BackroomDoor_Hinge") ?? GameObject.Find("SM_Door");
                if (bd != null) backroomDoor = bd.GetComponentInParent<InteractiveDoor>();
            }
        }

        private void Update()
        {
            if (_attackRunning) return;
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                SetAnimatorSpeed(0f);
                return;
            }

            if (_player == null) _player = FindAnyObjectByType<FirstPersonController>();

            float threat = GameManager.Instance.MonsterThreatLevel;
            if (threat <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }

            int desiredStage = ComputeStageForThreat(threat);

            if (_retreatTimer > 0f)
            {
                _retreatTimer -= Time.deltaTime;
                if (desiredStage == 2) desiredStage = 1; // Stay back in forest while repelled
            }

            if (desiredStage != _currentStage)
            {
                TransitionToStage(desiredStage);
            }

            switch (_currentStage)
            {
                case 1:
                    UpdateStage1Forest();
                    break;
                case 2:
                    UpdateStage2Window();
                    break;
                case 3:
                    UpdateStage3Backroom();
                    break;
                case 4:
                    UpdateStage4Stalking();
                    break;
            }
        }

        private void TransitionToStage(int newStage)
        {
            int prev = _currentStage;
            _currentStage = newStage;
            _flashlightExposure = 0f;

            if (newStage == 1)
            {
                Vector3 p = stage1ForestPoint != null ? stage1ForestPoint.position : new Vector3(4.2f, 0f, 0.4f);
                Quaternion r = stage1ForestPoint != null ? stage1ForestPoint.rotation : Quaternion.identity;
                if (prev == 2)
                {
                    // Walk/retreat smoothly back into the fog
                    _targetPosition = p;
                    _targetRotation = r;
                }
                else
                {
                    SnapToPoint(p, r);
                }
            }
            else if (newStage == 2)
            {
                Vector3 p = stage2WindowPoint != null ? stage2WindowPoint.position : new Vector3(3.15f, 0f, 11.05f);
                Quaternion r = stage2WindowPoint != null ? stage2WindowPoint.rotation : Quaternion.identity;
                SnapToPoint(p, r);
                ProceduralAudioBank.Instance?.PlayAtPoint(ProceduralAudioBank.Instance.WindowKnockClip, p + Vector3.up * 1.4f, 0.85f);
            }
            else if (newStage == 3)
            {
                Vector3 p = stage3BackroomPoint != null ? stage3BackroomPoint.position : new Vector3(6.25f, 0f, 19.65f);
                Quaternion r = stage3BackroomPoint != null ? stage3BackroomPoint.rotation : Quaternion.Euler(0f, 180f, 0f);
                SnapToPoint(p, r);
                _breathCooldown = 0.5f;
            }
            else if (newStage == 4)
            {
                Vector3 p = stage4DoorwayPoint != null ? stage4DoorwayPoint.position : new Vector3(5.85f, 0f, 17.55f);
                Quaternion r = stage4DoorwayPoint != null ? stage4DoorwayPoint.rotation : Quaternion.Euler(0f, 200f, 0f);
                SnapToPoint(p, r);
                _stage4StalkProgress = 0f;
                GameManager.Instance?.TriggerHorrorBurst(2.5f);
                UIManager.Instance?.ShowToast("Światła wariują... Coś skrada się tuż za drzwiami zaplecza!", 4.2f);
            }
        }

        private void UpdateStage1Forest()
        {
            Vector3 forestPos = stage1ForestPoint != null ? stage1ForestPoint.position : new Vector3(4.2f, 0f, 0.4f);
            float dist = Vector3.Distance(transform.position, forestPos);
            if (dist > 0.25f)
            {
                MoveToward(forestPos, stalkMoveSpeed * 1.35f);
            }
            else
            {
                SetAnimatorSpeed(0f);
                LookAtStoreOrPlayer(new Vector3(3.5f, 0f, 12.0f), 2f);
            }
        }

        private void UpdateStage2Window()
        {
            Vector3 winPos = stage2WindowPoint != null ? stage2WindowPoint.position : new Vector3(3.15f, 0f, 11.05f);
            float dist = Vector3.Distance(transform.position, winPos);
            if (dist > 0.2f)
            {
                MoveToward(winPos, stalkMoveSpeed);
            }
            else
            {
                SetAnimatorSpeed(0f);
                Vector3 lookTarget = _player != null ? _player.transform.position : new Vector3(5.2f, 0f, 14.0f);
                LookAtStoreOrPlayer(lookTarget, 3.5f);
            }

            // Check if player is shining flashlight directly on the Mutant for 2 seconds
            if (IsFlashlightShiningOnMe())
            {
                _flashlightExposure += Time.deltaTime;
                if (_flashlightExposure >= flashlightRepelDuration)
                {
                    _flashlightExposure = 0f;
                    _retreatTimer = retreatDuration;
                    ProceduralAudioBank.Instance?.PlayAtPoint(ProceduralAudioBank.Instance.RepelHissClip, GetHeadPosition(), 0.85f);
                    GameManager.Instance?.ReduceThreat(6f);
                    UIManager.Instance?.ShowToast("Światło latarki odepchnęło istotę z powrotem w las!", 3.2f);
                    TransitionToStage(1);
                }
            }
            else
            {
                _flashlightExposure = Mathf.Max(0f, _flashlightExposure - Time.deltaTime * 0.7f);
            }
        }

        private void UpdateStage3Backroom()
        {
            SetAnimatorSpeed(0f);
            Vector3 lookTarget = _player != null ? _player.transform.position : new Vector3(5.2f, 0f, 16.5f);
            LookAtStoreOrPlayer(lookTarget, 2.5f);

            // Spatial heavy breathing in dark backroom hallway
            _breathCooldown -= Time.deltaTime;
            if (_breathCooldown <= 0f)
            {
                _breathCooldown = Random.Range(3.2f, 5.0f);
                if (_breathingSource != null && ProceduralAudioBank.Instance != null && ProceduralAudioBank.Instance.BreathingClip != null)
                {
                    _breathingSource.pitch = Random.Range(0.76f, 0.90f);
                    _breathingSource.PlayOneShot(ProceduralAudioBank.Instance.BreathingClip, 0.85f);
                }
            }
        }

        private void UpdateStage4Stalking()
        {
            Vector3 doorPt = stage4DoorwayPoint != null ? stage4DoorwayPoint.position : new Vector3(5.85f, 0f, 17.55f);
            Vector3 shadowPt = stage4CounterShadowPoint != null ? stage4CounterShadowPoint.position : new Vector3(5.75f, 0f, 16.15f);

            bool playerLookingAtMe = IsPlayerLookingAtMe(0.45f);
            if (!playerLookingAtMe)
            {
                // Creep closer whenever the player turns away
                _stage4StalkProgress = Mathf.MoveTowards(_stage4StalkProgress, 1f, Time.deltaTime * 0.24f);
            }
            else
            {
                // Freeze or subtly slip half-step back into doorway shadows when spotted
                _stage4StalkProgress = Mathf.MoveTowards(_stage4StalkProgress, 0.35f, Time.deltaTime * 0.08f);
            }

            Vector3 desired = Vector3.Lerp(doorPt, shadowPt, _stage4StalkProgress);
            float dist = Vector3.Distance(transform.position, desired);
            if (dist > 0.12f && !playerLookingAtMe)
            {
                MoveToward(desired, stalkMoveSpeed * 0.85f);
            }
            else
            {
                SetAnimatorSpeed(0f);
                Vector3 lookTarget = _player != null ? _player.transform.position : new Vector3(5.2f, 0f, 14.0f);
                LookAtStoreOrPlayer(lookTarget, 6f);
            }

            // Heavy breathing & eerie presence
            _breathCooldown -= Time.deltaTime;
            if (_breathCooldown <= 0f)
            {
                _breathCooldown = Random.Range(2.2f, 3.6f);
                if (_breathingSource != null && ProceduralAudioBank.Instance != null && ProceduralAudioBank.Instance.BreathingClip != null)
                {
                    _breathingSource.pitch = Random.Range(0.70f, 0.85f);
                    _breathingSource.PlayOneShot(ProceduralAudioBank.Instance.BreathingClip, 0.95f);
                }
            }
        }

        /// <summary>
        /// Stage 5 (100% Threat): Visceral physical charge, backroom door burst, camera lock-on grab,
        /// intense camera shake, red vignette + VHS static over 2.5s, then fade to black + Police Report.
        /// </summary>
        public void BeginAttackSequence()
        {
            if (_attackRunning) return;
            _attackRunning = true;
            StartCoroutine(AttackSequenceRoutine());
        }

        private IEnumerator AttackSequenceRoutine()
        {
            if (_player == null) _player = FindFirstObjectByType<FirstPersonController>();
            EnsureFallbackPositions();

            // Lock player controls and clear HUD prompts/dialogue
            if (_player != null) _player.SetControlLocked(true);
            UIManager.Instance?.HideCustomerDialogue();
            UIManager.Instance?.SetInteractionPrompt("", false);

            // Position Mutant at backroom doorway if it was still outside so it sprints straight at the player
            Vector3 playerPos = _player != null ? _player.transform.position : new Vector3(6.35f, 0f, 14.05f);
            float startDist = Vector3.Distance(transform.position, playerPos);
            if (startDist > 7.5f || transform.position.z < 12.2f)
            {
                Vector3 burstPos = stage4DoorwayPoint != null ? stage4DoorwayPoint.position : new Vector3(5.85f, 0f, 17.55f);
                // If player is inside the backroom, burst from the doorway behind them
                if (playerPos.z > 17.0f)
                {
                    burstPos = new Vector3(4.5f, 0f, 15.2f);
                }
                SnapToPoint(burstPos, Quaternion.LookRotation((playerPos - burstPos).normalized));
            }

            // Burst backroom door open if needed
            if (backroomDoor != null && !backroomDoor.IsOpen)
            {
                backroomDoor.ForceBurstOpen();
            }

            // Trigger Roar + Horror Audio
            if (_animator != null)
            {
                _animator.SetTrigger(AnimRoarHash);
                _animator.SetFloat(AnimSpeedHash, 4.0f);
            }
            ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.MonsterRoarClip, 0.95f, 0.03f);
            ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.JumpscareStaticClip, 0.65f, 0f);

            float elapsed = 0f;
            bool attackTriggered = false;
            bool crunchPlayed = false;

            while (elapsed < attackSequenceDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / attackSequenceDuration);

                if (_player != null)
                {
                    Vector3 toPlayer = _player.transform.position - transform.position;
                    toPlayer.y = 0f;
                    float horizDist = toPlayer.magnitude;

                    // Sprint directly into player's face, stopping at visceral grab range (1.05m)
                    if (horizDist > 1.05f)
                    {
                        Vector3 dir = toPlayer.normalized;
                        transform.position += dir * (chargeSprintSpeed * Time.deltaTime);
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 14f);
                        SetAnimatorSpeed(4.0f);
                    }
                    else
                    {
                        SetAnimatorSpeed(0f);
                        if (toPlayer.sqrMagnitude > 0.001f)
                        {
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer.normalized), Time.deltaTime * 16f);
                        }
                        if (!attackTriggered)
                        {
                            attackTriggered = true;
                            if (_animator != null) _animator.SetTrigger(AnimAttackHash);
                            if (!crunchPlayed)
                            {
                                crunchPlayed = true;
                                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.CrunchHorrorClip, 0.95f, 0.04f);
                            }
                        }
                    }

                    // Smoothly grab & lock player camera onto Mutant's face with escalating shake
                    Vector3 facePos = GetHeadPosition();
                    float shake = Mathf.Lerp(0.015f, 0.11f, t * t);
                    _player.ApplyCameraGrabAndShake(facePos, Mathf.Lerp(6f, 16f, t), shake);
                }

                // Escalating red vignette & VHS static noise
                UIManager.Instance?.SetAttackSequenceOverlay(t);

                yield return null;
            }

            // Transition to fade-to-black + muffled crunching audio + diegetic Morning Police Report
            GameManager.Instance?.CompleteMonsterAttackToPoliceReport();
        }

        private bool IsFlashlightShiningOnMe()
        {
            if (_player == null || !_player.IsFlashlightOn || _player.PlayerCamera == null) return false;

            Transform camT = _player.PlayerCamera.transform;
            Vector3 target = GetChestPosition();
            Vector3 toMe = target - camT.position;
            float dist = toMe.magnitude;
            if (dist > flashlightMaxRange || dist < 0.2f) return false;

            float angle = Vector3.Angle(camT.forward, toMe / dist);
            if (angle > flashlightHalfAngleDeg) return false;

            // Line-of-sight check ignoring window glass triggers if any (allows shining through open window frames)
            if (Physics.Raycast(camT.position, toMe / dist, out RaycastHit hit, dist - 0.35f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform) && !hit.transform.name.ToLowerInvariant().Contains("window"))
                {
                    return false;
                }
            }
            return true;
        }

        private bool IsPlayerLookingAtMe(float dotThreshold)
        {
            if (_player == null || _player.PlayerCamera == null) return false;
            Transform camT = _player.PlayerCamera.transform;
            Vector3 toMe = (GetChestPosition() - camT.position).normalized;
            return Vector3.Dot(camT.forward, toMe) >= dotThreshold;
        }

        private void MoveToward(Vector3 destination, float speed)
        {
            Vector3 delta = destination - transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist > 0.01f)
            {
                Vector3 dir = delta / dist;
                float step = Mathf.Min(dist, speed * Time.deltaTime);
                transform.position += dir * step;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
                SetAnimatorSpeed(speed);
            }
            else
            {
                SetAnimatorSpeed(0f);
            }
        }

        private void LookAtStoreOrPlayer(Vector3 worldTarget, float turnSpeed)
        {
            Vector3 dir = worldTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), Time.deltaTime * turnSpeed);
            }
        }

        private void SnapToPoint(Vector3 pos, Quaternion rot)
        {
            transform.position = pos;
            transform.rotation = rot;
            _targetPosition = pos;
            _targetRotation = rot;
            SetAnimatorSpeed(0f);
        }

        private void SetAnimatorSpeed(float speed)
        {
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(AnimSpeedHash, speed);
            }
        }

        public Vector3 GetHeadPosition()
        {
            if (headFocusAnchor != null) return headFocusAnchor.position;
            if (_animator != null && _animator.isHuman)
            {
                Transform head = _animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) return head.position + Vector3.up * 0.05f;
            }
            return transform.position + Vector3.up * 1.68f;
        }

        public Vector3 GetChestPosition()
        {
            return transform.position + Vector3.up * 1.25f;
        }
    }
}
