using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Revoker
{
    public enum PlayerStance
    {
        Standing,
        Crouching,
        Prone
    }

    /// <summary>
    /// Grounded Call of Duty / tactical FPS controller with snappy Strafing & Direction Changes,
    /// Counter-Strafing & Accuracy Dead Zones, Q/E Wall-Clamped Leaning & Angle Slicing,
    /// Sliding & MW2019 Slide-Canceling, Variable-Height Jumping, 2-Tier Vaulting/Mantling, and Prone.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FPSController : MonoBehaviour
    {
        [Header("Core Movement")]
        public float walkSpeed = 7.4f;
        public float sprintSpeed = 10.6f;
        public float crouchSpeed = 4.4f;
        public float proneSpeed = 2.15f;
        public float adsSpeedMultiplier = 0.62f;
        public float jumpHeight = 1.6f;
        public float gravity = -24f;
        public float groundAccel = 34f;
        public float groundDecel = 26f;
        public float directionChangeAccel = 52f;
        public float airAccel = 12f;
        public float deadZoneSpeed = 0.85f;

        [Header("Leaning & Peeking")]
        public float leanOffset = 0.44f;
        public float leanRollDegrees = 11.5f;
        public float leanSpeed = 14f;

        [Header("Tactical Slide")]
        public float slideStartSpeed = 14.2f;
        public float slideDuration = 0.72f;
        public float slideMinEntrySpeed = 7.6f;
        public float slideCooldown = 0.85f;
        public float slideSprintGraceTime = 0.28f;

        [Header("Look")]
        public Transform cameraPivot;
        public float lookSensitivity = 0.14f;
        public float minPitch = -85f;
        public float maxPitch = 85f;

        [Header("Head Bob")]
        public float bobFrequency = 9.5f;
        public float bobAmplitude = 0.030f;

        [Header("Health")]
        public float maxHealth = 100f;

        [Header("Character Body & Perspective")]
        public PlayerBodyController bodyController;
        public WeaponSystem weaponSystem;
        public int playerBodyLayer = 8;
        public Vector3 thirdPersonOffset = new Vector3(0.52f, 0.24f, -2.35f);

        public static float GlobalSensitivity
        {
            get => PlayerPrefs.GetFloat("Revoker_Sens", 0.14f);
            set => PlayerPrefs.SetFloat("Revoker_Sens", Mathf.Clamp(value, 0.04f, 0.45f));
        }

        public float CurrentHealth { get; private set; }
        public float NormalizedSpeed { get; private set; }
        public bool IsGrounded => _body != null && _body.isGrounded;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public bool IsThirdPerson => _isThirdPerson;
        public Vector3 CurrentVelocity => _horizontalVel + Vector3.up * _verticalVel;
        public float CurrentHorizontalSpeed => _horizontalVel.magnitude;
        public float FovBonus => _fovBonus;
        public bool IsSliding => _isSliding;
        public bool IsRecentlySliding => _isSliding || (Time.time - _lastSlideEndTime) < 0.85f;
        public bool IsCrouching => _isCrouching;
        public PlayerStance Stance => _stance;
        public bool IsProne => _stance == PlayerStance.Prone;
        public bool IsCounterStrafed => _counterStrafeTimer > 0f;
        public bool IsInAccuracyDeadZone => IsGrounded && (_horizontalVel.magnitude <= deadZoneSpeed || _counterStrafeTimer > 0f);
        public float MovementSpreadFactor => IsInAccuracyDeadZone ? 0f : (!IsGrounded ? 1.8f : (IsProne || _isCrouching ? 0.25f : 1.0f));
        public float StanceRecoilMultiplier => IsProne ? 0.60f : (_isCrouching ? 0.82f : 1f);
        public float StanceSwayMultiplier => IsProne ? 0.35f : (_isCrouching ? 0.72f : 1f);
        public float CurrentLean => _leanCurrent;
        public bool IsVaulting => _isVaulting;
        public bool IsHighMantle => _isHighMantle;
        public float VaultProgress => _isVaulting ? Mathf.Clamp01(_vaultTimer) : 0f;
        public float VerticalVelocity => _verticalVel;
        public Vector2 LastLookDelta { get; private set; }
        public string ActiveStuntLabel => _stuntBadgeTimer > 0f ? _stuntLabel : (_isSliding ? "SLIDE" : "");

        public event Action<float, float> HealthChanged;
        public event Action Damaged;
        public event Action Jumped;
        public event Action<float> Landed;
        public event Action<bool> VaultStarted;

        CharacterController _body;
        Vector3 _horizontalVel;
        float _verticalVel;
        float _yaw;
        float _pitch;
        float _cameraRoll;
        float _scopeSwayYaw;
        float _scopeSwayPitch;
        float _fovBonus;
        float _bobTimer;
        float _pivotBaseY;
        float _landingDip;
        bool _wasGrounded = true;
        bool _isThirdPerson;
        Camera _cam;

        // Coyote & jump buffer
        float _coyoteTimer;
        float _jumpBufferTimer;

        // Slide / Crouch / Prone / Lean state
        bool _isSliding;
        bool _isCrouching;
        PlayerStance _stance = PlayerStance.Standing;
        float _slideTimer;
        float _lastSlideEndTime = -99f;
        float _sprintGraceTimer;
        Vector3 _lastSprintDir;
        Vector3 _slideDir;
        float _standingHeight = 1.8f;
        float _counterStrafeTimer;
        float _lastCounterStrafeBadgeTime = -99f;
        float _leanCurrent;
        float _leanTarget;
        float _strafeBankInput;
        bool _hasVerificationOverride;
        float _verifyLean;

        // Vault / Mantle state
        bool _isVaulting;
        bool _isHighMantle;
        bool _vaultHeavePlayed;
        bool _vaultLandPlayed;
        float _vaultTimer;
        float _vaultDuration = 0.36f;
        Vector3 _vaultStart;
        Vector3 _vaultLedgeApex;
        Vector3 _vaultTarget;

        // Additive camera jump/climb animation channels
        float _animPitch;
        float _animRoll;
        float _animPitchTarget;
        float _animRollTarget;

        // Movement badge
        string _stuntLabel = "";
        float _stuntBadgeTimer;

        // Optional verification drive hooks
        Vector2 _scriptMove;
        bool _hasScriptMove;
        bool _scriptJump;
        bool _scriptSlide;
        bool _scriptSprint;

        void Awake()
        {
            _body = GetComponent<CharacterController>();
            _standingHeight = _body != null ? _body.height : 1.8f;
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
            UpdateCameraRigEffects();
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
            if (bodyController != null)
                bodyController.SetLayerRecursive(playerBodyLayer);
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
                LastLookDelta = delta;
                float sens = GlobalSensitivity * (weaponSystem != null ? weaponSystem.CurrentLookSensitivityMultiplier : 1f);
                ApplyLookDelta(delta.x * sens, delta.y * sens);
            }
            else
            {
                LastLookDelta = Vector2.zero;
            }
        }

        public void SetScopeSway(float yawDeg, float pitchDeg)
        {
            _scopeSwayYaw = yawDeg;
            _scopeSwayPitch = pitchDeg;
        }

        public void ApplyLookDelta(float yawDelta, float pitchDelta)
        {
            _yaw += yawDelta;
            _pitch = Mathf.Clamp(_pitch - pitchDelta, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch + _scopeSwayPitch, _scopeSwayYaw, _cameraRoll);
        }

        public void SetLookAngles(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _cameraRoll);
        }

        public void AddRecoilKick(float yawDelta, float pitchDelta)
        {
            _yaw += yawDelta;
            _pitch = Mathf.Clamp(_pitch - pitchDelta, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _cameraRoll);
        }

        public void SetScriptMove(Vector2 move, bool active, bool sprint = false, bool jump = false, bool slide = false)
        {
            _scriptMove = move;
            _hasScriptMove = active;
            _scriptSprint = sprint;
            _scriptJump = jump;
            _scriptSlide = slide;
        }

        void SetStuntBadge(string label, float duration)
        {
            _stuntLabel = label;
            _stuntBadgeTimer = duration;
        }

        public void SetVerificationStance(PlayerStance stance, float lean)
        {
            _hasVerificationOverride = true;
            _stance = stance;
            _isCrouching = stance == PlayerStance.Crouching;
            _verifyLean = Mathf.Clamp(lean, -1f, 1f);
            _leanTarget = _verifyLean;
            _leanCurrent = _verifyLean;
        }

        void HandleMove()
        {
            float dt = Time.deltaTime;
            if (_stuntBadgeTimer > 0f) _stuntBadgeTimer -= dt;
            if (_counterStrafeTimer > 0f) _counterStrafeTimer -= dt;

            if (_isVaulting)
            {
                UpdateVault(dt);
                return;
            }

            var kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool sprint = false;
            bool jumpPressed = false;
            bool jumpHeld = false;
            bool crouchHeld = false;
            bool crouchPressed = false;
            bool pronePressed = false;
            float leanInput = 0f;

            if (kb != null)
            {
                input.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                        - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                input.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                        - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                sprint = kb.leftShiftKey.isPressed && (weaponSystem == null || !weaponSystem.IsScopedIn);
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
                jumpHeld = kb.spaceKey.isPressed;
                crouchHeld = kb.cKey.isPressed || kb.leftCtrlKey.isPressed;
                crouchPressed = kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame;
                bool zProne = kb.zKey.wasPressedThisFrame && (weaponSystem == null || !weaponSystem.IsScopedIn);
                pronePressed = kb.leftAltKey.wasPressedThisFrame || zProne;
                if (kb.qKey.isPressed) leanInput -= 1f;
                if (kb.eKey.isPressed) leanInput += 1f;
            }

            if (_hasScriptMove)
            {
                input = _scriptMove;
                sprint = _scriptSprint;
                if (_scriptJump) { jumpPressed = true; jumpHeld = true; _scriptJump = false; }
                if (_scriptSlide) { crouchPressed = true; crouchHeld = true; _scriptSlide = false; }
            }

            _strafeBankInput = input.x;
            if (input.sqrMagnitude > 1f) input.Normalize();

            if (jumpPressed) _jumpBufferTimer = 0.14f;
            else if (_jumpBufferTimer > 0f) _jumpBufferTimer -= dt;

            bool grounded = _body.isGrounded;
            if (grounded)
            {
                if (!_wasGrounded && _verticalVel < -3.2f)
                {
                    float impact = Mathf.Clamp01((-_verticalVel - 3.2f) / 13f);
                    _landingDip = Mathf.Lerp(0.055f, 0.19f, impact);
                    _animPitch += Mathf.Lerp(2.2f, 6.2f, impact);
                    _animRoll += (UnityEngine.Random.value > 0.5f ? 1f : -1f) * Mathf.Lerp(0.8f, 2.2f, impact);
                    GameAudio.Instance?.PlayJumpLand(impact);
                    Landed?.Invoke(impact);
                }
                _coyoteTimer = 0.13f;
            }
            else if (_coyoteTimer > 0f)
            {
                _coyoteTimer -= dt;
            }

            Vector3 wishDir = transform.right * input.x + transform.forward * input.y;

            // 2-Tier Vaulting & High Mantling (when jumping or airborne forward into a ledge)
            if (((!grounded && input.y > 0.25f) || (jumpPressed && input.y > 0.20f)) && TryStartVaultOrMantle())
                return;

            // Prone toggle (Left Alt always, or Z when not scoped in)
            if (grounded && pronePressed && !_isSliding)
            {
                _hasVerificationOverride = false;
                if (_stance == PlayerStance.Prone)
                {
                    if (CanStandTo(_standingHeight)) _stance = PlayerStance.Standing;
                    else if (CanStandTo(1.12f)) _stance = PlayerStance.Crouching;
                }
                else
                {
                    _stance = PlayerStance.Prone;
                }
            }

            // Track sprint-release grace window so releasing Shift to hit Ctrl/C slides effortlessly
            if (grounded && !_isSliding && _stance == PlayerStance.Standing
                && sprint && _horizontalVel.magnitude >= slideMinEntrySpeed)
            {
                _sprintGraceTimer = slideSprintGraceTime;
                _lastSprintDir = _horizontalVel.normalized;
            }
            else if (_sprintGraceTimer > 0f)
            {
                _sprintGraceTimer = Mathf.Max(0f, _sprintGraceTimer - dt);
            }

            // Tactical Slide, Slide-Cancel & Stance Transitions
            if (grounded)
            {
                if (_isSliding)
                {
                    _slideTimer -= dt;
                    if (wishDir.sqrMagnitude > 0.05f)
                        _slideDir = Vector3.Slerp(_slideDir, wishDir.normalized, dt * 1.5f).normalized;
                    float slideProgress = 1f - Mathf.Clamp01(_slideTimer / Mathf.Max(0.05f, slideDuration));
                    float targetSlideSpeed = Mathf.Lerp(slideStartSpeed, crouchSpeed * 1.15f, slideProgress * slideProgress);
                    _horizontalVel = _slideDir * targetSlideSpeed;

                    // MW2019 Slide-Cancel: tap Crouch or Jump after 0.14s to snap cleanly out of slide!
                    bool canCancel = _slideTimer < (slideDuration - 0.14f);
                    if (canCancel && (crouchPressed || jumpPressed))
                    {
                        _isSliding = false;
                        _lastSlideEndTime = Time.time;
                        _sprintGraceTimer = 0f;
                        float cancelCap = jumpPressed ? sprintSpeed * 0.92f : walkSpeed;
                        if (_horizontalVel.magnitude > cancelCap)
                            _horizontalVel = _horizontalVel.normalized * cancelCap;
                        _stance = CanStandTo(_standingHeight) ? PlayerStance.Standing : PlayerStance.Crouching;
                        SetStuntBadge("SLIDE CANCEL", 0.55f);
                        if (jumpPressed)
                        {
                            _coyoteTimer = 0f;
                            _jumpBufferTimer = 0f;
                            _verticalVel = Mathf.Sqrt(-2f * gravity * jumpHeight);
                            TriggerJumpFeedback();
                        }
                    }
                    else if (_slideTimer <= 0f)
                    {
                        _isSliding = false;
                        _lastSlideEndTime = Time.time;
                        _sprintGraceTimer = 0f;
                        if (_horizontalVel.magnitude > walkSpeed)
                            _horizontalVel = _horizontalVel.normalized * walkSpeed;
                        _stance = (crouchHeld || !CanStandTo(_standingHeight)) ? PlayerStance.Crouching : PlayerStance.Standing;
                    }
                }
                else if (crouchPressed
                    && ((sprint && _horizontalVel.magnitude >= slideMinEntrySpeed) || _sprintGraceTimer > 0f)
                    && _stance == PlayerStance.Standing
                    && (Time.time - _lastSlideEndTime) >= slideCooldown)
                {
                    _hasVerificationOverride = false;
                    Vector3 slideDir = wishDir.sqrMagnitude > 0.05f
                        ? wishDir.normalized
                        : (_lastSprintDir.sqrMagnitude > 0.01f ? _lastSprintDir : transform.forward);
                    StartSlide(slideDir);
                }
                else if (!_hasVerificationOverride)
                {
                    if (_stance == PlayerStance.Prone)
                    {
                        if (sprint || jumpPressed)
                        {
                            if (CanStandTo(_standingHeight)) { _stance = PlayerStance.Standing; _jumpBufferTimer = 0f; }
                            else if (CanStandTo(1.12f)) _stance = PlayerStance.Crouching;
                        }
                        else if (crouchPressed && CanStandTo(1.12f))
                        {
                            _stance = PlayerStance.Crouching;
                        }
                    }
                    else
                    {
                        _stance = (crouchHeld || !CanStandTo(_standingHeight)) ? PlayerStance.Crouching : PlayerStance.Standing;
                    }
                }
                _isCrouching = !_isSliding && _stance == PlayerStance.Crouching;
            }
            else
            {
                if (_isSliding)
                {
                    _isSliding = false;
                    _lastSlideEndTime = Time.time;
                    _sprintGraceTimer = 0f;
                }
                if (!_hasVerificationOverride) _stance = PlayerStance.Standing;
                _isCrouching = false;
            }

            // Lean target (disabled while sprinting or sliding)
            if (_hasVerificationOverride)
                _leanTarget = _verifyLean;
            else
                _leanTarget = (_isSliding || (sprint && input.y > 0.2f)) ? 0f : leanInput;
            _leanCurrent = Mathf.Lerp(_leanCurrent, _leanTarget, dt * leanSpeed);

            // Horizontal Strafing, Direction Changes & Counter-Strafing
            if (!_isSliding)
            {
                float weaponMul = weaponSystem != null ? weaponSystem.ActiveMoveSpeedMultiplier : 1f;
                float adsMul = (weaponSystem != null && weaponSystem.IsAiming) ? adsSpeedMultiplier : 1f;
                float baseSpd = _stance == PlayerStance.Prone
                    ? proneSpeed
                    : (_isCrouching ? crouchSpeed : (sprint && _leanTarget == 0f ? sprintSpeed : walkSpeed));
                float targetSpeed = baseSpd * weaponMul * adsMul;
                Vector3 targetVel = wishDir * targetSpeed;

                if (grounded)
                {
                    float curSpd = _horizontalVel.magnitude;
                    if (curSpd > 2.4f && wishDir.sqrMagnitude > 0.1f && Vector3.Dot(_horizontalVel / curSpd, wishDir.normalized) < -0.35f)
                    {
                        // Counter-strafe instant stop + accuracy dead-zone window!
                        _horizontalVel *= 0.18f;
                        _counterStrafeTimer = 0.24f;
                        if (Time.time - _lastCounterStrafeBadgeTime > 1.0f)
                        {
                            _lastCounterStrafeBadgeTime = Time.time;
                            SetStuntBadge("COUNTER-STRAFE", 0.45f);
                        }
                    }
                    else
                    {
                        bool reversingOrCutting = curSpd > 0.8f && wishDir.sqrMagnitude > 0.05f && Vector3.Dot(_horizontalVel / curSpd, wishDir.normalized) < 0.25f;
                        bool sprintCoasting = !reversingOrCutting && _sprintGraceTimer > 0f && curSpd > targetSpeed;
                        float accel = wishDir.sqrMagnitude < 0.01f
                            ? groundDecel
                            : (reversingOrCutting ? directionChangeAccel : (sprintCoasting ? 10f : groundAccel));
                        _horizontalVel = Vector3.MoveTowards(_horizontalVel, targetVel, accel * dt);
                    }
                }
                else
                {
                    if (_horizontalVel.magnitude > targetSpeed && Vector3.Dot(_horizontalVel.normalized, wishDir) > 0.35f)
                        _horizontalVel = Vector3.MoveTowards(_horizontalVel, wishDir * _horizontalVel.magnitude, airAccel * dt);
                    else
                        _horizontalVel = Vector3.MoveTowards(_horizontalVel, targetVel, airAccel * dt);
                }
            }

            // Grounded Jump (blocked while Prone; variable apex height on early Space release)
            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && _stance != PlayerStance.Prone)
            {
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                _verticalVel = Mathf.Sqrt(-2f * gravity * jumpHeight);
                TriggerJumpFeedback();
            }

            if (!grounded && _verticalVel > 2.5f && !jumpHeld && !_hasScriptMove)
                _verticalVel *= Mathf.Pow(0.25f, dt * 8f);

            if (grounded && _verticalVel < 0f)
                _verticalVel = -2f;

            _verticalVel += gravity * dt;

            // Smooth CharacterController height for Prone / Slide / Crouch / Stand
            float desiredHeight = _isSliding ? 0.92f : (_stance == PlayerStance.Prone ? 0.52f : (_isCrouching ? 1.12f : _standingHeight));
            _body.height = Mathf.Lerp(_body.height, desiredHeight, dt * 16f);
            _body.center = new Vector3(0f, _body.height * 0.5f, 0f);

            _wasGrounded = grounded;
            _body.Move((_horizontalVel + Vector3.up * _verticalVel) * dt);

            float horizSpeed = _horizontalVel.magnitude;
            NormalizedSpeed = Mathf.Clamp01(horizSpeed / sprintSpeed);
            UpdateHeadBob(horizSpeed);
        }

        void StartSlide(Vector3 dir)
        {
            _isSliding = true;
            _slideTimer = slideDuration;
            _sprintGraceTimer = 0f;
            _slideDir = dir;
            _horizontalVel = dir * slideStartSpeed;
            GameAudio.Instance?.PlaySlide();
            SetStuntBadge("SLIDE", 0.70f);
        }

        bool CanStandTo(float targetHeight)
        {
            Vector3 origin = transform.position + Vector3.up * 0.35f;
            float castDist = Mathf.Max(0.1f, targetHeight - 0.55f);
            if (Physics.SphereCast(origin, 0.30f, Vector3.up, out var hit, castDist, ~(1 << playerBodyLayer), QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<FPSController>() != null;
            return true;
        }

        void TriggerJumpFeedback()
        {
            _animPitch = -2.2f;
            _landingDip = 0.045f;
            GameAudio.Instance?.PlayJumpTakeoff();
            Jumped?.Invoke();
        }

        bool TryStartVaultOrMantle()
        {
            int mask = ~(1 << playerBodyLayer);
            Vector3 lowOrigin = transform.position + Vector3.up * 0.65f;
            if (!Physics.Raycast(lowOrigin, transform.forward, out var wallHit, 0.96f, mask, QueryTriggerInteraction.Ignore))
                return false;
            if (wallHit.collider.GetComponentInParent<EnemyTarget>() != null) return false;

            Vector3 highOrigin = transform.position + Vector3.up * 2.55f;
            if (Physics.Raycast(highOrigin, transform.forward, 0.98f, mask, QueryTriggerInteraction.Ignore))
                return false;

            Vector3 topProbe = wallHit.point + transform.forward * 0.38f + Vector3.up * 2.05f;
            if (Physics.Raycast(topProbe, Vector3.down, out var topHit, 2.15f, mask, QueryTriggerInteraction.Ignore))
            {
                float heightGain = topHit.point.y - transform.position.y;
                if (topHit.normal.y > 0.72f && heightGain >= 0.50f && heightGain <= 2.35f)
                {
                    // Ensure clear headroom on top of the ledge
                    if (Physics.SphereCast(topHit.point + Vector3.up * 0.45f, 0.28f, Vector3.up, out _, 1.15f, mask, QueryTriggerInteraction.Ignore))
                        return false;

                    _isHighMantle = heightGain > 1.20f;
                    _isVaulting = true;
                    _isSliding = false;
                    _stance = PlayerStance.Standing;
                    _vaultTimer = 0f;
                    _vaultDuration = _isHighMantle ? 0.54f : 0.36f;
                    _vaultStart = transform.position;

                    // Stage-1 apex stays horizontally clear in front of the obstacle face (ZERO no-clipping!)
                    float clearance = (_body != null ? _body.radius : 0.36f) + 0.08f;
                    Vector3 horizWallNormal = new Vector3(wallHit.normal.x, 0f, wallHit.normal.z);
                    if (horizWallNormal.sqrMagnitude < 0.01f) horizWallNormal = -transform.forward;
                    horizWallNormal.Normalize();
                    Vector3 apexHoriz = wallHit.point + horizWallNormal * clearance;
                    _vaultLedgeApex = new Vector3(apexHoriz.x, topHit.point.y + 0.06f, apexHoriz.z);

                    _vaultTarget = topHit.point + Vector3.up * 0.06f + transform.forward * 0.46f;
                    _verticalVel = 0f;
                    _vaultHeavePlayed = false;
                    _vaultLandPlayed = false;

                    GameAudio.Instance?.PlayLedgeGrab();
                    VaultStarted?.Invoke(_isHighMantle);
                    SetStuntBadge(_isHighMantle ? "MANTLE" : "VAULT", 0.65f);
                    return true;
                }
            }
            return false;
        }

        void UpdateVault(float dt)
        {
            _vaultTimer += dt / Mathf.Max(0.18f, _vaultDuration);
            float t = Mathf.Clamp01(_vaultTimer);
            Vector3 next;

            if (t < 0.58f)
            {
                // Stage 1: Vertical pull-up clear of the obstacle face
                float u = t / 0.58f;
                float easeUp = 1f - Mathf.Pow(1f - u, 3f);
                float horizX = Mathf.Lerp(_vaultStart.x, _vaultLedgeApex.x, easeUp);
                float horizZ = Mathf.Lerp(_vaultStart.z, _vaultLedgeApex.z, easeUp);
                float y = Mathf.Lerp(_vaultStart.y, _vaultLedgeApex.y, easeUp);
                next = new Vector3(horizX, y, horizZ);

                _animPitchTarget = (_isHighMantle ? 9.5f : 5.5f) * Mathf.Sin(u * Mathf.PI);
                _animRollTarget = -(_isHighMantle ? 7.5f : 5.0f) * Mathf.Sin(u * Mathf.PI);

                if (!_vaultHeavePlayed && t >= 0.22f)
                {
                    _vaultHeavePlayed = true;
                    GameAudio.Instance?.PlayVault();
                }
            }
            else
            {
                // Stage 2: Forward step-over & foot-plant onto top surface
                float u = (t - 0.58f) / 0.42f;
                float smooth = u * u * (3f - 2f * u);
                next = Vector3.Lerp(_vaultLedgeApex, _vaultTarget, smooth);
                next.y += Mathf.Sin(u * Mathf.PI) * 0.06f;

                _animPitchTarget = 0f;
                _animRollTarget = 3.2f * Mathf.Sin(u * Mathf.PI);

                if (!_vaultLandPlayed && t >= 0.88f)
                {
                    _vaultLandPlayed = true;
                    _landingDip = 0.065f;
                    GameAudio.Instance?.PlayJumpLand(0.42f);
                }
            }

            _body.Move(next - transform.position);
            UpdateHeadBob(0f);

            if (t >= 1f)
            {
                _isVaulting = false;
                _animPitchTarget = 0f;
                _animRollTarget = 0f;
                _verticalVel = 0f;
                _horizontalVel = transform.forward * Mathf.Max(walkSpeed * 0.78f, _horizontalVel.magnitude);
            }
        }

        void UpdateCameraRigEffects()
        {
            float dt = Time.deltaTime;
            float slideRoll = _isSliding ? -4.5f : 0f;
            float leanRoll = -_leanCurrent * leanRollDegrees;
            float strafeRoll = (_leanTarget == 0f && !_isSliding) ? (-_strafeBankInput * 1.6f) : 0f;
            float targetRoll = slideRoll + leanRoll + strafeRoll;
            _cameraRoll = Mathf.Lerp(_cameraRoll, targetRoll, dt * 12f);

            if (!_isVaulting)
            {
                _animPitchTarget = 0f;
                _animRollTarget = 0f;
            }
            _animPitch = Mathf.Lerp(_animPitch, _animPitchTarget, dt * 11f);
            _animRoll = Mathf.Lerp(_animRoll, _animRollTarget, dt * 11f);

            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch + _scopeSwayPitch + _animPitch, _scopeSwayYaw, _cameraRoll + _animRoll);

            float targetFovBonus = 0f;
            if (_isSliding) targetFovBonus = 7f;
            else if (_horizontalVel.magnitude > walkSpeed + 1.2f) targetFovBonus = 5f;

            _fovBonus = Mathf.Lerp(_fovBonus, targetFovBonus, dt * 8f);
        }

        void UpdateHeadBob(float horizSpeed)
        {
            if (cameraPivot == null) return;

            _landingDip = Mathf.Lerp(_landingDip, 0f, Time.deltaTime * 12f);

            float bobOffset = 0f;
            if (_body.isGrounded && !_isSliding && horizSpeed > 0.35f)
            {
                _bobTimer += Time.deltaTime * bobFrequency * Mathf.Clamp(horizSpeed / walkSpeed, 0.6f, 1.4f);
                bobOffset = Mathf.Sin(_bobTimer) * bobAmplitude * Mathf.Clamp01(horizSpeed / walkSpeed);
            }
            else
            {
                _bobTimer = 0f;
            }

            float targetPivotY = _isSliding ? 0.85f : (_stance == PlayerStance.Prone ? 0.42f : (_isCrouching ? 1.02f : _pivotBaseY));

            // Wall-clamped horizontal lean offset (prevents clipping camera through corner walls!)
            float desiredLeanX = _leanCurrent * leanOffset;
            if (Mathf.Abs(desiredLeanX) > 0.01f)
            {
                Vector3 rayOrigin = transform.position + Vector3.up * targetPivotY;
                Vector3 leanDir = transform.right * Mathf.Sign(desiredLeanX);
                float maxDist = Mathf.Abs(desiredLeanX);
                if (Physics.SphereCast(rayOrigin, 0.16f, leanDir, out var hit, maxDist, ~(1 << playerBodyLayer), QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<FPSController>() == null)
                        desiredLeanX = Mathf.Sign(desiredLeanX) * Mathf.Max(0f, hit.distance - 0.06f);
                }
            }

            Vector3 lp = cameraPivot.localPosition;
            lp.x = Mathf.Lerp(lp.x, desiredLeanX, Time.deltaTime * leanSpeed);
            lp.y = Mathf.Lerp(lp.y, targetPivotY + bobOffset - _landingDip, Time.deltaTime * 16f);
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
