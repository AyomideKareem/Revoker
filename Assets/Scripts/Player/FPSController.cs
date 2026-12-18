using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Revoker
{
    /// <summary>
    /// High-mobility tactical FPS controller with wallrunning, wall-jumping, exo double-jump,
    /// momentum sliding, automatic ledge vaulting, jump-pad integration, and dynamic camera roll/FOV.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FPSController : MonoBehaviour
    {
        [Header("Core Movement")]
        public float walkSpeed = 7.8f;
        public float sprintSpeed = 11.4f;
        public float crouchSpeed = 4.5f;
        public float jumpHeight = 1.75f;
        public float gravity = -24f;
        public float groundAccel = 22f;
        public float airAccel = 9f;

        [Header("Stunt Movement")]
        public float wallRunSpeed = 14.2f;
        public float wallRunGravity = -2.4f;
        public float wallRunMaxDuration = 2.1f;
        public float wallJumpUpSpeed = 10.2f;
        public float wallJumpAwaySpeed = 10.5f;
        public float wallRunCameraTilt = 14f;
        public float slideStartSpeed = 15.8f;
        public float slideDuration = 0.85f;
        public float slideMinEntrySpeed = 6.2f;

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
        public bool IsWallRunning => _isWallRunning;
        public bool IsSliding => _isSliding;
        public bool IsCrouching => _isCrouching;
        public string ActiveStuntLabel => _stuntBadgeTimer > 0f ? _stuntLabel : (_isWallRunning ? "WALLRUN" : (_isSliding ? "SLIDE" : ""));

        public event Action<float, float> HealthChanged;
        public event Action Damaged;

        CharacterController _body;
        Vector3 _horizontalVel;
        float _verticalVel;
        float _yaw;
        float _pitch;
        float _cameraRoll;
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
        int _airJumpsRemaining = 1;

        // Wallrun state
        bool _isWallRunning;
        bool _wallRight;
        Vector3 _wallNormal;
        Vector3 _lastWallNormal;
        float _wallRunTimer;
        float _wallRunCooldown;
        float _wallStepTimer;

        // Slide / Crouch state
        bool _isSliding;
        bool _isCrouching;
        float _slideTimer;
        Vector3 _slideDir;
        float _standingHeight = 1.8f;

        // Vault / Mantle state
        bool _isVaulting;
        float _vaultTimer;
        Vector3 _vaultStart;
        Vector3 _vaultTarget;

        // Stunt badge & launch
        string _stuntLabel = "";
        float _stuntBadgeTimer;
        float _launchFovTimer;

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
                float sens = GlobalSensitivity;
                ApplyLookDelta(delta.x * sens, delta.y * sens);
            }
        }

        public void ApplyLookDelta(float yawDelta, float pitchDelta)
        {
            _yaw += yawDelta;
            _pitch = Mathf.Clamp(_pitch - pitchDelta, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _cameraRoll);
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

        public void LaunchFromPad(Vector3 worldVelocity)
        {
            _isWallRunning = false;
            _isSliding = false;
            _isVaulting = false;
            _horizontalVel = new Vector3(worldVelocity.x, 0f, worldVelocity.z);
            _verticalVel = worldVelocity.y;
            _airJumpsRemaining = 1;
            _wallRunCooldown = 0.15f;
            _launchFovTimer = 0.85f;
            SetStuntBadge("LAUNCH PAD", 0.9f);
        }

        void SetStuntBadge(string label, float duration)
        {
            _stuntLabel = label;
            _stuntBadgeTimer = duration;
        }

        void HandleMove()
        {
            float dt = Time.deltaTime;
            if (_stuntBadgeTimer > 0f) _stuntBadgeTimer -= dt;
            if (_wallRunCooldown > 0f) _wallRunCooldown -= dt;
            if (_launchFovTimer > 0f) _launchFovTimer -= dt;

            if (_isVaulting)
            {
                UpdateVault(dt);
                return;
            }

            var kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool sprint = false;
            bool jumpPressed = false;
            bool crouchHeld = false;
            bool crouchPressed = false;

            if (kb != null)
            {
                input.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                        - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                input.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                        - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                sprint = kb.leftShiftKey.isPressed;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
                crouchHeld = kb.cKey.isPressed || kb.leftCtrlKey.isPressed;
                crouchPressed = kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame;
            }

            if (_hasScriptMove)
            {
                input = _scriptMove;
                sprint = _scriptSprint;
                if (_scriptJump) { jumpPressed = true; _scriptJump = false; }
                if (_scriptSlide) { crouchPressed = true; crouchHeld = true; }
            }

            if (input.sqrMagnitude > 1f) input.Normalize();

            if (jumpPressed) _jumpBufferTimer = 0.12f;
            else if (_jumpBufferTimer > 0f) _jumpBufferTimer -= dt;

            bool grounded = _body.isGrounded;
            if (grounded)
            {
                if (!_wasGrounded && _verticalVel < -4f)
                    _landingDip = Mathf.Clamp(-_verticalVel * 0.012f, 0.04f, 0.14f);
                _coyoteTimer = 0.14f;
                _airJumpsRemaining = 1;
                _lastWallNormal = Vector3.zero;
                if (_isWallRunning) EndWallRun();
            }
            else if (_coyoteTimer > 0f)
            {
                _coyoteTimer -= dt;
            }

            Vector3 wishDir = transform.right * input.x + transform.forward * input.y;

            // 1. Check automatic ledge vault when airborne moving forward into a ledge
            if (!grounded && !_isWallRunning && input.y > 0.35f && TryStartVault())
                return;

            // 2. Check / update Wallrun
            if (!grounded)
                UpdateWallRun(input, dt);

            // 3. Slide & Crouch logic
            if (grounded)
            {
                if (crouchPressed && !_isSliding && _horizontalVel.magnitude >= slideMinEntrySpeed)
                {
                    StartSlide(wishDir.sqrMagnitude > 0.01f ? wishDir.normalized : transform.forward);
                }
                else if (_isSliding)
                {
                    _slideTimer -= dt;
                    _horizontalVel = Vector3.MoveTowards(_horizontalVel, _slideDir * crouchSpeed, 11f * dt);
                    if (_slideTimer <= 0f || !crouchHeld)
                        _isSliding = false;
                }

                _isCrouching = !_isSliding && (crouchHeld || !CanStandUp());
            }
            else
            {
                _isSliding = false;
                _isCrouching = false;
            }

            // 4. Horizontal acceleration
            if (_isWallRunning)
            {
                Vector3 wallFwd = Vector3.Cross(_wallNormal, Vector3.up);
                if (Vector3.Dot(wallFwd, transform.forward) < 0f) wallFwd = -wallFwd;
                float speed = Mathf.Max(wallRunSpeed, _horizontalVel.magnitude);
                _horizontalVel = wallFwd * speed - _wallNormal * 2.8f;
                _verticalVel = Mathf.MoveTowards(_verticalVel, wallRunGravity, 16f * dt);

                _wallStepTimer -= dt;
                if (_wallStepTimer <= 0f)
                {
                    _wallStepTimer = 0.24f;
                    GameAudio.Instance?.PlayWallRunStep();
                }
            }
            else if (!_isSliding)
            {
                float weaponMul = weaponSystem != null ? weaponSystem.ActiveMoveSpeedMultiplier : 1f;
                float targetSpeed = (_isCrouching ? crouchSpeed : (sprint ? sprintSpeed : walkSpeed)) * weaponMul;
                Vector3 targetVel = wishDir * targetSpeed;
                float accel = grounded ? groundAccel : airAccel;

                // Preserve slide-hop / walljump excess air momentum when steering in same direction
                if (!grounded && _horizontalVel.magnitude > targetSpeed && Vector3.Dot(_horizontalVel.normalized, wishDir) > 0.35f)
                    _horizontalVel = Vector3.MoveTowards(_horizontalVel, wishDir * _horizontalVel.magnitude, airAccel * dt);
                else
                    _horizontalVel = Vector3.MoveTowards(_horizontalVel, targetVel, accel * dt);
            }

            // 5. Jump / Wall-Jump / Exo Double-Jump
            if (_jumpBufferTimer > 0f)
            {
                if (_isWallRunning)
                {
                    // Wall-Jump Kick!
                    Vector3 wallFwd = Vector3.Cross(_wallNormal, Vector3.up);
                    if (Vector3.Dot(wallFwd, transform.forward) < 0f) wallFwd = -wallFwd;
                    _horizontalVel = _wallNormal * wallJumpAwaySpeed + wallFwd * Mathf.Max(11.5f, _horizontalVel.magnitude * 0.92f);
                    _verticalVel = wallJumpUpSpeed;
                    _lastWallNormal = _wallNormal;
                    _wallRunCooldown = 0.28f;
                    _airJumpsRemaining = 1;
                    EndWallRun();
                    _jumpBufferTimer = 0f;
                    GameAudio.Instance?.PlayExoJump();
                    SetStuntBadge("WALL JUMP", 0.65f);
                }
                else if (_coyoteTimer > 0f)
                {
                    // Ground / Slide-Hop Jump
                    bool wasSlide = _isSliding;
                    _isSliding = false;
                    _coyoteTimer = 0f;
                    _jumpBufferTimer = 0f;
                    _verticalVel = Mathf.Sqrt(-2f * gravity * jumpHeight);
                    if (wasSlide)
                    {
                        _horizontalVel *= 1.08f;
                        SetStuntBadge("SLIDE HOP", 0.6f);
                    }
                }
                else if (_airJumpsRemaining > 0)
                {
                    // Exo-Thruster Double Jump!
                    _airJumpsRemaining--;
                    _jumpBufferTimer = 0f;
                    _verticalVel = Mathf.Sqrt(-2f * gravity * (jumpHeight * 0.96f));
                    if (wishDir.sqrMagnitude > 0.05f)
                        _horizontalVel = wishDir.normalized * Mathf.Max(_horizontalVel.magnitude, walkSpeed * 1.15f);
                    GameAudio.Instance?.PlayExoJump();
                    SetStuntBadge("EXO JUMP", 0.55f);
                }
            }

            if (grounded && _verticalVel < 0f)
                _verticalVel = -2f;

            if (!_isWallRunning)
                _verticalVel += gravity * dt;

            // Smooth CharacterController height for slide/crouch
            float desiredHeight = _isSliding ? 0.95f : (_isCrouching ? 1.15f : _standingHeight);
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
            _slideDir = dir;
            _horizontalVel = dir * Mathf.Max(slideStartSpeed, _horizontalVel.magnitude + 3.2f);
            GameAudio.Instance?.PlaySlide();
            SetStuntBadge("SLIDE", 0.75f);
        }

        bool CanStandUp()
        {
            Vector3 origin = transform.position + Vector3.up * 0.55f;
            if (Physics.SphereCast(origin, 0.34f, Vector3.up, out var hit, _standingHeight - 0.52f, ~(1 << playerBodyLayer), QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<FPSController>() != null;
            return true;
        }

        void UpdateWallRun(Vector2 input, float dt)
        {
            if (_isWallRunning)
            {
                _wallRunTimer -= dt;
                bool stillOnWall = CheckWallSide(_wallRight ? transform.right : -transform.right, out RaycastHit hit);
                if (!stillOnWall || _wallRunTimer <= 0f || input.y < -0.1f)
                {
                    _lastWallNormal = _wallNormal;
                    _wallRunCooldown = 0.25f;
                    EndWallRun();
                }
                else
                {
                    _wallNormal = hit.normal;
                }
                return;
            }

            if (_wallRunCooldown > 0f || (input.y <= 0.1f && _horizontalVel.magnitude < 5.5f))
                return;

            RaycastHit lHit = default;
            bool rightHit = CheckWallSide(transform.right, out RaycastHit rHit);
            bool leftHit = !rightHit && CheckWallSide(-transform.right, out lHit);

            if (rightHit || leftHit)
            {
                RaycastHit chosen = rightHit ? rHit : lHit;
                // Avoid re-attaching to the exact same wall immediately after jumping off it
                if (_lastWallNormal.sqrMagnitude > 0.1f && Vector3.Dot(chosen.normal, _lastWallNormal) > 0.85f)
                    return;

                _isWallRunning = true;
                _wallRight = rightHit;
                _wallNormal = chosen.normal;
                _wallRunTimer = wallRunMaxDuration;
                _wallStepTimer = 0.05f;
                _airJumpsRemaining = 1;
                if (_verticalVel < 1.5f) _verticalVel = 1.5f;
                SetStuntBadge("WALLRUN", 0.5f);
            }
        }

        bool CheckWallSide(Vector3 sideDir, out RaycastHit bestHit)
        {
            bestHit = default;
            int mask = ~(1 << playerBodyLayer);
            Vector3 origin = transform.position + Vector3.up * 1.15f;
            if (Physics.Raycast(origin, sideDir, out var hit, 0.82f, mask, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.normal.y) < 0.25f && hit.collider.GetComponentInParent<EnemyTarget>() == null && hit.collider.GetComponentInParent<FPSController>() == null)
                {
                    bestHit = hit;
                    return true;
                }
            }
            return false;
        }

        void EndWallRun()
        {
            _isWallRunning = false;
        }

        bool TryStartVault()
        {
            int mask = ~(1 << playerBodyLayer);
            Vector3 lowOrigin = transform.position + Vector3.up * 0.65f;
            if (!Physics.Raycast(lowOrigin, transform.forward, out var wallHit, 0.85f, mask, QueryTriggerInteraction.Ignore))
                return false;
            if (wallHit.collider.GetComponentInParent<EnemyTarget>() != null) return false;

            // Check space above ledge is clear
            Vector3 highOrigin = transform.position + Vector3.up * 2.15f;
            if (Physics.Raycast(highOrigin, transform.forward, 0.95f, mask, QueryTriggerInteraction.Ignore))
                return false;

            // Probe downward onto the ledge top surface
            Vector3 topProbe = wallHit.point + transform.forward * 0.35f + Vector3.up * 1.55f;
            if (Physics.Raycast(topProbe, Vector3.down, out var topHit, 1.65f, mask, QueryTriggerInteraction.Ignore))
            {
                float heightGain = topHit.point.y - transform.position.y;
                if (topHit.normal.y > 0.72f && heightGain >= 0.5f && heightGain <= 2.05f)
                {
                    _isVaulting = true;
                    _vaultTimer = 0f;
                    _vaultStart = transform.position;
                    _vaultTarget = topHit.point + Vector3.up * 0.08f + transform.forward * 0.35f;
                    _airJumpsRemaining = 1;
                    GameAudio.Instance?.PlayVault();
                    SetStuntBadge("VAULT", 0.55f);
                    return true;
                }
            }
            return false;
        }

        void UpdateVault(float dt)
        {
            _vaultTimer += dt / 0.22f;
            float t = Mathf.Clamp01(_vaultTimer);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            Vector3 next = Vector3.Lerp(_vaultStart, _vaultTarget, ease);
            next.y += Mathf.Sin(t * Mathf.PI) * 0.22f;
            _body.Move(next - transform.position);
            if (t >= 1f)
            {
                _isVaulting = false;
                _verticalVel = 0f;
                _horizontalVel = transform.forward * Mathf.Max(walkSpeed, _horizontalVel.magnitude);
            }
        }

        void UpdateCameraRigEffects()
        {
            float dt = Time.deltaTime;
            float targetRoll = _isWallRunning ? (_wallRight ? wallRunCameraTilt : -wallRunCameraTilt)
                : (_isSliding ? -4.5f : 0f);
            _cameraRoll = Mathf.Lerp(_cameraRoll, targetRoll, dt * 10f);

            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _cameraRoll);

            float targetFovBonus = 0f;
            if (_launchFovTimer > 0f) targetFovBonus = 12f;
            else if (_isWallRunning) targetFovBonus = 10f;
            else if (_isSliding) targetFovBonus = 9f;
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

            float targetPivotY = _isSliding ? 0.85f : (_isCrouching ? 1.02f : _pivotBaseY);
            Vector3 lp = cameraPivot.localPosition;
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
