using UnityEngine;
using UnityEngine.InputSystem;

namespace RopuchNightShift
{
    /// <summary>
    /// First-person movement, mouse look (New Input System), sprint, head-bob,
    /// inspect zoom (RMB), and toggleable flashlight (F).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.6f;
        [SerializeField] private float sprintSpeed = 5.6f;
        [SerializeField] private float gravity = -18f;

        [Header("Look")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float defaultFov = 65f;
        [SerializeField] private float zoomFov = 38f;

        [Header("Head Bob")]
        [SerializeField] private float bobSpeed = 9.5f;
        [SerializeField] private float bobAmount = 0.045f;

        [Header("Flashlight")]
        [SerializeField] private Light flashlight;

        private CharacterController _controller;
        private float _pitch;
        private float _verticalVelocity;
        private float _bobTimer;
        private float _lastBobSin;
        private Vector3 _baseCamLocalPos;
        private bool _flashlightOn = true;
        private bool _controlLocked = false;

        public Camera PlayerCamera => playerCamera;
        public Transform CameraPivot => cameraPivot;
        public Light Flashlight => flashlight;
        public bool IsFlashlightOn => _flashlightOn && flashlight != null && flashlight.enabled;
        public bool IsControlLocked => _controlLocked;

        public void SetControlLocked(bool locked)
        {
            _controlLocked = locked;
            if (locked && cameraPivot != null)
            {
                cameraPivot.localPosition = _baseCamLocalPos;
            }
        }

        /// <summary>
        /// Smoothly locks the player camera onto a world target (e.g. Mutant's face) with intense shake.
        /// </summary>
        public void ApplyCameraGrabAndShake(Vector3 worldTarget, float slerpSpeed, float shakeIntensity)
        {
            if (cameraPivot == null) return;

            // Rotate yaw on player transform and pitch on cameraPivot for clean Slerp lock-on
            Vector3 toTarget = worldTarget - cameraPivot.position;
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                Quaternion desiredWorldRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                Vector3 euler = desiredWorldRot.eulerAngles;
                Quaternion targetBodyRot = Quaternion.Euler(0f, euler.y, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetBodyRot, Time.deltaTime * slerpSpeed);

                float targetPitch = euler.x > 180f ? euler.x - 360f : euler.x;
                targetPitch = Mathf.Clamp(targetPitch, -75f, 75f);
                _pitch = Mathf.Lerp(_pitch, targetPitch, Time.deltaTime * slerpSpeed);
                cameraPivot.localRotation = Quaternion.Slerp(
                    cameraPivot.localRotation,
                    Quaternion.Euler(_pitch, 0f, Random.Range(-shakeIntensity * 140f, shakeIntensity * 140f)),
                    Time.deltaTime * slerpSpeed * 1.4f);
            }

            Vector3 shakeOffset = new Vector3(
                Random.Range(-shakeIntensity, shakeIntensity),
                Random.Range(-shakeIntensity, shakeIntensity),
                Random.Range(-shakeIntensity * 0.4f, shakeIntensity * 0.4f));
            cameraPivot.localPosition = _baseCamLocalPos + shakeOffset;

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, 48f, Time.deltaTime * 4f);
            }
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraPivot == null && playerCamera != null)
            {
                cameraPivot = playerCamera.transform;
            }
            if (cameraPivot != null)
            {
                _baseCamLocalPos = cameraPivot.localPosition;
            }
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (flashlight != null)
            {
                flashlight.enabled = _flashlightOn;
            }
            if (playerCamera != null)
            {
                playerCamera.fieldOfView = defaultFov;
            }
        }

        private void Update()
        {
            if (_controlLocked) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            HandleLook();
            HandleMovement();
            HandleFlashlight();
            HandleZoomAndEffects();
        }

        private void HandleLook()
        {
            if (Mouse.current == null || cameraPivot == null) return;

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                return;
            }

            Vector2 delta = Mouse.current.delta.ReadValue();
            float fovScale = playerCamera != null ? (playerCamera.fieldOfView / defaultFov) : 1f;
            float yaw = delta.x * mouseSensitivity * fovScale;
            float pitchDelta = delta.y * mouseSensitivity * fovScale;

            transform.Rotate(Vector3.up * yaw);
            _pitch = Mathf.Clamp(_pitch - pitchDelta, -82f, 82f);
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            Keyboard kb = Keyboard.current;
            Vector2 moveInput = Vector2.zero;
            bool sprinting = false;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
                sprinting = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }

            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

            float speed = sprinting ? sprintSpeed : walkSpeed;
            Vector3 horizontal = (transform.right * moveInput.x + transform.forward * moveInput.y) * speed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 motion = horizontal + Vector3.up * _verticalVelocity;
            _controller.Move(motion * Time.deltaTime);

            // Head bob & footstep cadence
            if (cameraPivot != null)
            {
                bool isMoving = _controller.isGrounded && moveInput.sqrMagnitude > 0.05f;
                if (isMoving)
                {
                    float freq = sprinting ? bobSpeed * 1.35f : bobSpeed;
                    _bobTimer += Time.deltaTime * freq;
                    float sin = Mathf.Sin(_bobTimer);
                    float cos = Mathf.Cos(_bobTimer * 0.5f);

                    Vector3 bobOffset = new Vector3(cos * bobAmount * 0.6f, sin * bobAmount, 0f);
                    cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, _baseCamLocalPos + bobOffset, Time.deltaTime * 14f);

                    if (_lastBobSin > -0.7f && sin <= -0.7f)
                    {
                        ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.FootstepClip, sprinting ? 0.38f : 0.24f, 0.12f);
                    }
                    _lastBobSin = sin;
                }
                else
                {
                    _bobTimer = 0f;
                    _lastBobSin = 0f;
                    cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, _baseCamLocalPos, Time.deltaTime * 10f);
                }
            }
        }

        private void HandleFlashlight()
        {
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                _flashlightOn = !_flashlightOn;
                if (flashlight != null)
                {
                    flashlight.enabled = _flashlightOn;
                }
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.ClickClip, 0.55f);
            }

            // Subtle flashlight flicker during intense horror bursts
            if (flashlight != null && _flashlightOn && GameManager.Instance != null && GameManager.Instance.HorrorBurstActive)
            {
                flashlight.intensity = Random.value < 0.25f ? 0.6f : 3.8f;
            }
            else if (flashlight != null && _flashlightOn)
            {
                flashlight.intensity = Mathf.Lerp(flashlight.intensity, 3.8f, Time.deltaTime * 15f);
            }
        }

        private void HandleZoomAndEffects()
        {
            if (playerCamera == null) return;

            bool zooming = Mouse.current != null && Mouse.current.rightButton.isPressed;
            float targetFov = zooming ? zoomFov : defaultFov;
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, Time.deltaTime * 10f);

            if (GameManager.Instance != null && GameManager.Instance.HorrorBurstActive && cameraPivot != null)
            {
                Vector3 jitter = new Vector3(Random.Range(-0.012f, 0.012f), Random.Range(-0.012f, 0.012f), 0f);
                cameraPivot.localPosition += jitter;
            }
        }
    }
}
