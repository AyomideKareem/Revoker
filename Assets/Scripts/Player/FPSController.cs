using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Revoker
{
    /// <summary>
    /// Modular first-person character controller using CharacterController and Input System.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FPSController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 7.5f;
        public float sprintSpeed = 11f;
        public float jumpHeight = 1.6f;
        public float gravity = -24f;
        public float groundAccel = 18f;
        public float airAccel = 6f;

        [Header("Look")]
        public Transform cameraPivot;
        public float lookSensitivity = 0.14f;
        public float minPitch = -85f;
        public float maxPitch = 85f;

        [Header("Head Bob")]
        public float bobFrequency = 9.5f;
        public float bobAmplitude = 0.032f;

        [Header("Health")]
        public float maxHealth = 100f;

        [Header("Character Body & Perspective")]
        public PlayerBodyController bodyController;
        public WeaponSystem weaponSystem;
        public int playerBodyLayer = 8;
        public Vector3 thirdPersonOffset = new Vector3(0.52f, 0.24f, -2.35f);

        public float CurrentHealth { get; private set; }
        public float NormalizedSpeed { get; private set; }
        public bool IsGrounded => _body != null && _body.isGrounded;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public bool IsThirdPerson => _isThirdPerson;

        public event Action<float, float> HealthChanged;
        public event Action Damaged;

        CharacterController _body;
        Vector3 _horizontalVel;
        float _verticalVel;
        float _yaw;
        float _pitch;
        float _bobTimer;
        float _pivotBaseY;
        float _landingDip;
        bool _wasGrounded = true;
        bool _isThirdPerson;
        Camera _cam;

        // Optional verification drive hooks
        Vector2 _scriptMove;
        bool _hasScriptMove;

        void Awake()
        {
            _body = GetComponent<CharacterController>();
            CurrentHealth = maxHealth;
            _yaw = transform.eulerAngles.y;

            if (cameraPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }
            if (cameraPivot != null)
            {
                _pivotBaseY = cameraPivot.localPosition.y;
                _pitch = NormalizeSignedAngle(cameraPivot.localEulerAngles.x);
            }
        }

        void Start()
        {
            _cam = Camera.main;
            if (bodyController == null) bodyController = GetComponentInChildren<PlayerBodyController>(true);
            if (weaponSystem == null) weaponSystem = GetComponentInChildren<WeaponSystem>(true);
            ApplyPerspective();
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
                SetThirdPerson(!_isThirdPerson);

            HandleLook();
            HandleMove();
            UpdateCameraPerspectivePosition();
        }

        public void SetThirdPerson(bool enabled)
        {
            _isThirdPerson = enabled;
            ApplyPerspective();
        }

        void ApplyPerspective()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                int mask = 1 << playerBodyLayer;
                if (_isThirdPerson) _cam.cullingMask |= mask;
                else _cam.cullingMask &= ~mask;
            }
            if (weaponSystem != null)
                weaponSystem.SetFirstPersonVisible(!_isThirdPerson);
        }

        void UpdateCameraPerspectivePosition()
        {
            if (_cam == null || cameraPivot == null) return;
            Vector3 desiredLocal = Vector3.zero;
            if (_isThirdPerson)
            {
                Vector3 worldPivot = cameraPivot.position;
                Vector3 worldTarget = cameraPivot.TransformPoint(thirdPersonOffset);
                Vector3 delta = worldTarget - worldPivot;
                float dist = delta.magnitude;
                if (dist > 0.05f && Physics.SphereCast(worldPivot, 0.18f, delta / dist, out var hit, dist, ~(1 << playerBodyLayer), QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<FPSController>() == null)
                        desiredLocal = thirdPersonOffset.normalized * Mathf.Max(0.4f, hit.distance - 0.12f);
                    else
                        desiredLocal = thirdPersonOffset;
                }
                else
                {
                    desiredLocal = thirdPersonOffset;
                }
            }
            _cam.transform.localPosition = Vector3.Lerp(_cam.transform.localPosition, desiredLocal, Time.deltaTime * 14f);
        }

        void HandleLook()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }

                Vector2 delta = mouse.delta.ReadValue();
                ApplyLookDelta(delta.x * lookSensitivity, delta.y * lookSensitivity);
            }
        }

        public void ApplyLookDelta(float yawDelta, float pitchDelta)
        {
            _yaw += yawDelta;
            _pitch = Mathf.Clamp(_pitch - pitchDelta, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        public void SetLookAngles(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        public void AddRecoilKick(float yawDelta, float pitchDelta)
        {
            _yaw += yawDelta;
            _pitch = Mathf.Clamp(_pitch - pitchDelta, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        public void SetScriptMove(Vector2 move, bool active)
        {
            _scriptMove = move;
            _hasScriptMove = active;
        }

        void HandleMove()
        {
            var kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool sprint = false;
            bool jump = false;

            if (kb != null)
            {
                input.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                        - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                input.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                        - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                sprint = kb.leftShiftKey.isPressed;
                jump = kb.spaceKey.wasPressedThisFrame;
            }

            if (_hasScriptMove)
                input = _scriptMove;

            if (input.sqrMagnitude > 1f) input.Normalize();

            float targetSpeed = sprint ? sprintSpeed : walkSpeed;
            Vector3 wishDir = transform.right * input.x + transform.forward * input.y;
            Vector3 targetVel = wishDir * targetSpeed;

            float accel = _body.isGrounded ? groundAccel : airAccel;
            _horizontalVel = Vector3.MoveTowards(_horizontalVel, targetVel, accel * Time.deltaTime);

            if (_body.isGrounded)
            {
                if (!_wasGrounded && _verticalVel < -4f)
                    _landingDip = Mathf.Clamp(-_verticalVel * 0.012f, 0.04f, 0.14f);

                _verticalVel = -2f;
                if (jump)
                    _verticalVel = Mathf.Sqrt(-2f * gravity * jumpHeight);
            }

            _wasGrounded = _body.isGrounded;
            _verticalVel += gravity * Time.deltaTime;

            Vector3 motion = _horizontalVel + Vector3.up * _verticalVel;
            _body.Move(motion * Time.deltaTime);

            float horizSpeed = _horizontalVel.magnitude;
            NormalizedSpeed = Mathf.Clamp01(horizSpeed / sprintSpeed);
            UpdateHeadBob(horizSpeed);
        }

        void UpdateHeadBob(float horizSpeed)
        {
            if (cameraPivot == null) return;

            _landingDip = Mathf.Lerp(_landingDip, 0f, Time.deltaTime * 12f);

            float bobOffset = 0f;
            if (_body.isGrounded && horizSpeed > 0.35f)
            {
                _bobTimer += Time.deltaTime * bobFrequency * Mathf.Clamp(horizSpeed / walkSpeed, 0.6f, 1.4f);
                bobOffset = Mathf.Sin(_bobTimer) * bobAmplitude * Mathf.Clamp01(horizSpeed / walkSpeed);
            }
            else
            {
                _bobTimer = 0f;
            }

            Vector3 lp = cameraPivot.localPosition;
            lp.y = Mathf.Lerp(lp.y, _pivotBaseY + bobOffset - _landingDip, Time.deltaTime * 16f);
            cameraPivot.localPosition = lp;
        }

        public void TakeDamage(float amount)
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
            Damaged?.Invoke();
            GameAudio.Instance?.PlayPlayerHurt();

            if (CurrentHealth <= 0f)
                GameLoop.Instance?.Lose();
        }

        public void Heal(float amount)
        {
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        static float NormalizeSignedAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
    }
}
