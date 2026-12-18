using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Revoker
{
    public enum EnemyBehavior
    {
        Stationary,
        PatrolStrafe,
        Chaser
    }

    public enum EnemyRole
    {
        Rifleman,
        Flanker,
        Marksman,
        Heavy
    }

    public enum TacticalState
    {
        Patrol,
        Investigate,
        Engage,
        Flank,
        SeekCover,
        ReloadCover,
        Suppress
    }

    /// <summary>
    /// Coordinated NavMesh tactical squad AI with role archetypes, cover-seeking,
    /// lateral flanking, magazine reload cycles, ballistic lead prediction, and wall-safe gunfire.
    /// </summary>
    public class EnemyTarget : MonoBehaviour, IDamageable
    {
        [Header("Role & Stats")]
        public EnemyRole role = EnemyRole.Rifleman;
        public EnemyBehavior behavior = EnemyBehavior.PatrolStrafe;
        public float maxHealth = 85f;
        public int scoreValue = 150;

        [Header("Tactical Movement")]
        public float strafeDistance = 5.5f;
        public float moveSpeed = 4.0f;
        public float sprintSpeed = 5.8f;
        public float preferredRange = 14f;

        [Header("Combat")]
        public bool canShoot = true;
        public float fireCooldown = 2.1f;
        public int burstCount = 3;
        public float burstInterval = 0.13f;
        public int magazineSize = 15;
        public float reloadDuration = 1.6f;
        public float bulletSpeed = 48f;
        public float bulletDamage = 6f;
        public float bulletSpreadDegrees = 2.8f;
        public float sightRange = 48f;
        public float leadPredictionFactor = 0.42f;
        public Mesh bulletMesh;

        [Header("Rig References")]
        public Transform visualRoot;
        public Transform coreVisual;
        public Transform muzzlePoint;
        public Transform muzzleFlash;
        public Light muzzleLight;
        public Animator animator;
        public Transform weaponHolder;

        public float CurrentHealth { get; private set; }
        public bool IsAlive { get; private set; } = true;
        public TacticalState CurrentState => _state;

        NavMeshAgent _agent;
        AudioSource _gunAudio;
        Vector3 _spawnPos;
        Vector3 _lastKnownPlayerPos;
        float _lastDirectSightTime = -999f;
        float _decisionTimer;
        float _fireTimer;
        float _crouchTimer;
        float _reloadTimer;
        int _ammoInMag;
        bool _isCrouching;
        bool _isFiringBurst;
        float _flashTimer;
        float _smoothMoveX;
        float _smoothMoveZ;
        TacticalState _state = TacticalState.Patrol;

        Transform _handAttachR;
        Transform _handAttachL;
        Renderer[] _renderers;
        MaterialPropertyBlock _flashBlock;
        Coroutine _flashRoutine;
        readonly RaycastHit[] _losHits = new RaycastHit[16];

        public void ApplyRoleProfile(EnemyRole assignedRole)
        {
            role = assignedRole;
            switch (role)
            {
                case EnemyRole.Rifleman:
                    maxHealth = 85f; scoreValue = 150;
                    moveSpeed = 4.0f; sprintSpeed = 5.6f; preferredRange = 16f;
                    sightRange = 48f; burstCount = 3; magazineSize = 15;
                    bulletSpeed = 48f; bulletDamage = 6f; bulletSpreadDegrees = 2.7f; leadPredictionFactor = 0.42f;
                    break;
                case EnemyRole.Flanker:
                    maxHealth = 75f; scoreValue = 175;
                    moveSpeed = 4.6f; sprintSpeed = 6.4f; preferredRange = 10f;
                    sightRange = 44f; burstCount = 4; magazineSize = 16;
                    bulletSpeed = 46f; bulletDamage = 5.5f; bulletSpreadDegrees = 3.4f; leadPredictionFactor = 0.45f;
                    break;
                case EnemyRole.Marksman:
                    maxHealth = 70f; scoreValue = 225;
                    moveSpeed = 3.4f; sprintSpeed = 4.8f; preferredRange = 30f;
                    sightRange = 75f; burstCount = 2; fireCooldown = 2.6f; magazineSize = 10;
                    bulletSpeed = 66f; bulletDamage = 10f; bulletSpreadDegrees = 1.3f; leadPredictionFactor = 0.58f;
                    break;
                case EnemyRole.Heavy:
                    maxHealth = 145f; scoreValue = 250;
                    moveSpeed = 3.1f; sprintSpeed = 4.3f; preferredRange = 18f;
                    sightRange = 48f; burstCount = 5; burstInterval = 0.11f; magazineSize = 25;
                    bulletSpeed = 46f; bulletDamage = 6f; bulletSpreadDegrees = 3.6f; leadPredictionFactor = 0.35f;
                    break;
            }
        }

        void Awake()
        {
            CurrentHealth = maxHealth;
            _ammoInMag = magazineSize;
            _spawnPos = transform.position;
            _fireTimer = Random.Range(0.7f, fireCooldown);
            _decisionTimer = Random.Range(0.05f, 0.35f);

            _agent = GetComponent<NavMeshAgent>();
            if (_agent != null)
            {
                _agent.updateRotation = false;
                _agent.speed = moveSpeed;
            }

            _gunAudio = GetComponent<AudioSource>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            _handAttachR = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ValveBiped.Bip01_R_Hand");
            _handAttachL = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ValveBiped.Bip01_L_Hand");

            if (visualRoot == null) visualRoot = transform;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _flashBlock = new MaterialPropertyBlock();

            if (muzzleFlash != null) muzzleFlash.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            GameLoop.Instance?.RegisterEnemy(this);
            SquadCoordinator.Instance?.Register(this);
        }

        void OnDisable()
        {
            SquadCoordinator.Instance?.Unregister(this);
        }

        void Start()
        {
            SquadCoordinator.Instance?.Register(this);
            if (_gunAudio != null && _gunAudio.clip == null && GameAudio.Instance != null)
                _gunAudio.clip = GameAudio.Instance.ShootClip;
        }

        public void ReceiveSquadAlert(Vector3 position, bool isDirectSight)
        {
            if (!IsAlive) return;
            _lastKnownPlayerPos = position;
            if (isDirectSight)
                _lastDirectSightTime = Mathf.Max(_lastDirectSightTime, Time.time - 1.5f);

            if (_state == TacticalState.Patrol)
            {
                _state = TacticalState.Investigate;
                SetDestinationSafe(position, sprintSpeed);
            }
        }

        void Update()
        {
            if (!IsAlive) return;
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            float dt = Time.deltaTime;
            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && muzzleFlash != null)
                    muzzleFlash.gameObject.SetActive(false);
            }

            var player = GameLoop.Instance != null ? GameLoop.Instance.Player : null;
            bool hasSight = CheckPlayerVisibility(player);

            _decisionTimer -= dt;
            if (_decisionTimer <= 0f)
            {
                _decisionTimer = Random.Range(0.30f, 0.48f);
                EvaluateTacticalState(player, hasSight);
            }

            UpdateFacingAndAnimation(player, hasSight, dt);
            UpdateCombat(player, hasSight, dt);
        }

        void LateUpdate()
        {
            if (weaponHolder == null || _handAttachR == null) return;

            if (!IsAlive)
            {
                weaponHolder.position = _handAttachR.position;
                weaponHolder.rotation = _handAttachR.rotation;
                return;
            }

            Vector3 aimDir = transform.forward;
            if (_handAttachL != null)
            {
                Vector3 handSpan = _handAttachL.position - _handAttachR.position;
                if (handSpan.sqrMagnitude > 0.002f)
                    aimDir = Vector3.Slerp(transform.forward, handSpan.normalized, 0.35f).normalized;
            }

            weaponHolder.position = _handAttachR.position + transform.up * -0.02f + aimDir * 0.06f;
            weaponHolder.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
        }

        bool CheckPlayerVisibility(FPSController player)
        {
            if (player == null) return false;
            Vector3 safeOrigin = GetSafeFireOrigin();
            Vector3 target = player.transform.position + Vector3.up * 1.15f;
            Vector3 delta = target - safeOrigin;
            float dist = delta.magnitude;
            if (dist > sightRange) return false;

            // 150-deg forward vision cone (or 360-deg close awareness within 11m / already alerted)
            bool recentlyAlerted = (Time.time - _lastDirectSightTime) < 6f;
            if (!recentlyAlerted && dist > 11f)
            {
                Vector3 flatDir = new Vector3(delta.x, 0f, delta.z).normalized;
                if (Vector3.Dot(transform.forward, flatDir) < 0.25f)
                    return false;
            }

            if (!HasClearLineOfSight(safeOrigin, target))
                return false;

            _lastKnownPlayerPos = player.transform.position;
            _lastDirectSightTime = Time.time;
            SquadCoordinator.Instance?.ReportPlayerSpotted(player.transform.position, this);
            return true;
        }

        void EvaluateTacticalState(FPSController player, bool hasSight)
        {
            if (player == null) return;

            // 1. Reloading in cover
            if (_state == TacticalState.ReloadCover)
            {
                if (_reloadTimer > 0f)
                {
                    _isCrouching = true;
                    StopAgent();
                    return;
                }
                _ammoInMag = magazineSize;
                _isCrouching = false;
                _state = hasSight ? TacticalState.Engage : TacticalState.Investigate;
            }

            // 2. Need reload -> seek cover if possible
            if (_ammoInMag <= 0)
            {
                if (TryFindCoverPoint(player.transform.position, out Vector3 coverPt))
                {
                    _state = TacticalState.SeekCover;
                    _isCrouching = false;
                    SetDestinationSafe(coverPt, sprintSpeed);
                }
                else
                {
                    _state = TacticalState.ReloadCover;
                    _reloadTimer = reloadDuration;
                    _isCrouching = true;
                    StopAgent();
                }
                return;
            }

            // 3. Arrived at cover while seeking cover -> crouch & reload/recover
            if (_state == TacticalState.SeekCover)
            {
                if (_agent == null || !_agent.isOnNavMesh || _agent.remainingDistance <= 0.9f)
                {
                    _state = TacticalState.ReloadCover;
                    _reloadTimer = _ammoInMag <= 0 ? reloadDuration : 1.1f;
                    _isCrouching = true;
                    StopAgent();
                }
                return;
            }

            float distToPlayer = Vector3.Distance(transform.position, player.transform.position);

            if (hasSight)
            {
                _isCrouching = false;
                if (role == EnemyRole.Marksman)
                {
                    _state = TacticalState.Engage;
                    // Micro-strafe along high ground catwalk
                    Vector3 side = transform.right * (Random.value > 0.5f ? 2.4f : -2.4f);
                    if (NavMesh.SamplePosition(_spawnPos + side, out var hit, 3f, NavMesh.AllAreas))
                        SetDestinationSafe(hit.position, moveSpeed);
                }
                else if (role == EnemyRole.Flanker && distToPlayer > 7f)
                {
                    _state = TacticalState.Flank;
                    int flankSide = SquadCoordinator.Instance != null ? SquadCoordinator.Instance.GetAssignedFlankSide(this) : 1;
                    if (flankSide == 0) flankSide = Random.value > 0.5f ? 1 : -1;
                    Vector3 flankPt = player.transform.position + player.transform.right * (flankSide * 8.5f) - player.transform.forward * 2f;
                    if (NavMesh.SamplePosition(flankPt, out var hit, 8f, NavMesh.AllAreas))
                        SetDestinationSafe(hit.position, sprintSpeed);
                    else
                        SetDestinationSafe(player.transform.position, sprintSpeed);
                }
                else
                {
                    _state = TacticalState.Engage;
                    int slot = SquadCoordinator.Instance != null ? SquadCoordinator.Instance.GetAssignedFlankSide(this) : 0;
                    if (distToPlayer > preferredRange + 5f && role != EnemyRole.Heavy)
                    {
                        Vector3 advance = player.transform.position + player.transform.right * (slot * 5.5f);
                        SetDestinationSafe(advance, sprintSpeed);
                    }
                    else
                    {
                        // Tactical combat strafe around current position
                        Vector3 strafeTarget = transform.position + transform.right * ((slot != 0 ? slot : (Random.value > 0.5f ? 1 : -1)) * Random.Range(2.5f, 5f));
                        if (NavMesh.SamplePosition(strafeTarget, out var hit, 4f, NavMesh.AllAreas))
                            SetDestinationSafe(hit.position, moveSpeed);
                    }
                }
                return;
            }

            // No direct sight right now
            bool hasRecentIntel = (Time.time - _lastDirectSightTime) < 4.5f;
            if (hasRecentIntel && role != EnemyRole.Marksman)
            {
                _state = TacticalState.Investigate;
                _isCrouching = false;
                int slot = SquadCoordinator.Instance != null ? SquadCoordinator.Instance.GetAssignedFlankSide(this) : 0;
                Vector3 huntPt = _lastKnownPlayerPos + Vector3.right * (slot * 3.5f);
                SetDestinationSafe(huntPt, sprintSpeed);
            }
            else if (SquadCoordinator.Instance != null && SquadCoordinator.Instance.HasIntel && role != EnemyRole.Marksman)
            {
                _state = TacticalState.Investigate;
                _isCrouching = false;
                SetDestinationSafe(SquadCoordinator.Instance.LastKnownPlayerPos, moveSpeed);
            }
            else
            {
                _state = TacticalState.Patrol;
                _isCrouching = false;
                if (_agent != null && _agent.isOnNavMesh && (!_agent.hasPath || _agent.remainingDistance < 0.8f))
                {
                    Vector2 rnd = Random.insideUnitCircle * strafeDistance;
                    Vector3 patrolTarget = _spawnPos + new Vector3(rnd.x, 0f, rnd.y);
                    if (NavMesh.SamplePosition(patrolTarget, out var hit, 4f, NavMesh.AllAreas))
                        SetDestinationSafe(hit.position, moveSpeed * 0.7f);
                }
            }
        }

        bool TryFindCoverPoint(Vector3 threatPos, out Vector3 bestPoint)
        {
            bestPoint = transform.position;
            float bestScore = float.MinValue;
            Vector3 threatEye = threatPos + Vector3.up * 1.4f;

            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f * Mathf.Deg2Rad;
                Vector3 sample = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(5f, 10f);
                if (!NavMesh.SamplePosition(sample, out var hit, 3.5f, NavMesh.AllAreas))
                    continue;

                // True geometric cover: no LoS from crouch height at candidate to threat
                if (!HasClearLineOfSight(hit.position + Vector3.up * 1.15f, threatEye))
                {
                    float dist = Vector3.Distance(transform.position, hit.position);
                    float score = 20f - dist;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPoint = hit.position;
                    }
                }
            }
            return bestScore > float.MinValue;
        }

        void SetDestinationSafe(Vector3 target, float speed)
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
            _agent.isStopped = false;
            _agent.speed = speed;
            _agent.SetDestination(target);
        }

        void StopAgent()
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        void UpdateFacingAndAnimation(FPSController player, bool hasSight, float dt)
        {
            if (_reloadTimer > 0f) _reloadTimer -= dt;
            if (_crouchTimer > 0f) _crouchTimer -= dt;

            Vector3 lookDir = Vector3.zero;
            if (hasSight && player != null)
                lookDir = player.transform.position - transform.position;
            else if (_agent != null && _agent.velocity.sqrMagnitude > 0.15f)
                lookDir = _agent.velocity;
            else if (_state == TacticalState.Investigate)
                lookDir = _lastKnownPlayerPos - transform.position;

            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 8.5f);
            }

            if (animator != null)
            {
                Vector3 vel = (_agent != null && _agent.enabled) ? _agent.velocity : Vector3.zero;
                Vector3 localVel = transform.InverseTransformDirection(vel) / Mathf.Max(1f, sprintSpeed);
                _smoothMoveX = Mathf.Lerp(_smoothMoveX, Mathf.Clamp(localVel.x, -1f, 1f), dt * 10f);
                _smoothMoveZ = Mathf.Lerp(_smoothMoveZ, Mathf.Clamp(localVel.z, -1f, 1f), dt * 10f);
                animator.SetFloat("MoveX", _smoothMoveX);
                animator.SetFloat("MoveZ", _smoothMoveZ);
                animator.SetBool("Crouch", _isCrouching);
            }
        }

        void UpdateCombat(FPSController player, bool hasSight, float dt)
        {
            if (!canShoot || player == null || _isFiringBurst || _state == TacticalState.ReloadCover || _ammoInMag <= 0)
                return;

            _fireTimer -= dt;
            if (_fireTimer > 0f || !hasSight) return;

            StartCoroutine(FireBurstCoroutine(player));
        }

        IEnumerator FireBurstCoroutine(FPSController player)
        {
            _isFiringBurst = true;
            int shots = Mathf.Min(burstCount, _ammoInMag);
            for (int i = 0; i < shots && IsAlive; i++)
            {
                if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                    break;

                Vector3 safeOrigin = GetSafeFireOrigin();
                Vector3 rawTarget = player.transform.position + Vector3.up * 1.15f;
                if (!HasClearLineOfSight(safeOrigin, rawTarget))
                    break;

                // Smart ballistic lead prediction against fast wallrunning/sliding players
                float dist = Vector3.Distance(safeOrigin, rawTarget);
                float leadTime = Mathf.Clamp(dist / Mathf.Max(10f, bulletSpeed), 0f, 0.42f) * leadPredictionFactor;
                Vector3 playerVel = player.CurrentVelocity;
                Vector3 leadOffset = new Vector3(playerVel.x, playerVel.y * 0.35f, playerVel.z) * leadTime;
                Vector3 aimedTarget = rawTarget + leadOffset;

                Vector3 muzzlePos = muzzlePoint != null ? muzzlePoint.position : safeOrigin + transform.forward * 0.55f;
                Vector3 dir = ApplySpread((aimedTarget - safeOrigin).normalized, bulletSpreadDegrees);

                _ammoInMag--;
                FireSingleBullet(safeOrigin, muzzlePos, dir);
                yield return new WaitForSeconds(burstInterval);
            }

            _fireTimer = fireCooldown + Random.Range(-0.3f, 0.45f);
            _isFiringBurst = false;
        }

        void FireSingleBullet(Vector3 safeOrigin, Vector3 muzzlePos, Vector3 dir)
        {
            animator?.SetTrigger("Fire");
            if (_gunAudio != null && _gunAudio.clip != null)
            {
                _gunAudio.pitch = Random.Range(0.92f, 1.08f);
                _gunAudio.PlayOneShot(_gunAudio.clip, 0.55f * GameAudio.SFXVol);
            }

            if (muzzleFlash != null)
            {
                muzzleFlash.gameObject.SetActive(true);
                muzzleFlash.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                _flashTimer = 0.045f;
            }

            VfxPool.Instance?.SpawnBullet(
                safeOrigin,
                muzzlePos,
                dir,
                bulletSpeed,
                0.22f,
                bulletDamage,
                1f,
                false,
                bulletMesh,
                Palette.EnemyCore);
        }

        Vector3 GetSafeFireOrigin()
        {
            float eyeHeight = _isCrouching ? 1.05f : 1.42f;
            return transform.position + Vector3.up * eyeHeight;
        }

        bool HasClearLineOfSight(Vector3 origin, Vector3 target)
        {
            Vector3 delta = target - origin;
            float dist = delta.magnitude;
            if (dist < 0.01f) return true;

            int count = Physics.RaycastNonAlloc(origin, delta / dist, _losHits, dist, ~0, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            Collider closestNonEnemy = null;
            for (int i = 0; i < count; i++)
            {
                var h = _losHits[i];
                if (h.collider == null || h.collider.GetComponentInParent<EnemyTarget>() != null)
                    continue;
                if (h.distance < minDist)
                {
                    minDist = h.distance;
                    closestNonEnemy = h.collider;
                }
            }

            if (closestNonEnemy == null) return true;
            return closestNonEnemy.GetComponentInParent<FPSController>() != null;
        }

        static Vector3 ApplySpread(Vector3 dir, float spreadDegrees)
        {
            float rad = spreadDegrees * Mathf.Deg2Rad;
            Vector2 off = Random.insideUnitCircle * Mathf.Tan(rad);
            return (Quaternion.LookRotation(dir) * new Vector3(off.x, off.y, 1f)).normalized;
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, bool isCritical)
        {
            if (!IsAlive) return;

            CurrentHealth -= amount;
            animator?.SetTrigger("Hit");
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(HitFeedbackCoroutine());

            var player = GameLoop.Instance != null ? GameLoop.Instance.Player : null;
            if (player != null)
            {
                _lastKnownPlayerPos = player.transform.position;
                _lastDirectSightTime = Time.time;
                SquadCoordinator.Instance?.ReportPlayerSpotted(player.transform.position, this);

                // Tactical retreat to cover when hurt below 50% HP
                if (CurrentHealth > 0f && CurrentHealth < maxHealth * 0.5f && _state != TacticalState.SeekCover && _state != TacticalState.ReloadCover)
                {
                    if (TryFindCoverPoint(player.transform.position, out Vector3 coverPt))
                    {
                        _state = TacticalState.SeekCover;
                        SetDestinationSafe(coverPt, sprintSpeed);
                    }
                }
            }

            if (CurrentHealth <= 0f)
                Die();
        }

        IEnumerator HitFeedbackCoroutine()
        {
            if (_renderers != null)
            {
                _flashBlock.SetColor("_BaseColor", Palette.TextLight);
                foreach (var r in _renderers)
                    if (r != null) r.SetPropertyBlock(_flashBlock);
            }

            yield return new WaitForSeconds(0.065f);

            if (_renderers != null)
            {
                foreach (var r in _renderers)
                    if (r != null) r.SetPropertyBlock(null);
            }
        }

        void Die()
        {
            IsAlive = false;
            StopAllCoroutines();
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            if (_renderers != null)
            {
                foreach (var r in _renderers)
                    if (r != null) r.SetPropertyBlock(null);
            }
            if (muzzleFlash != null) muzzleFlash.gameObject.SetActive(false);

            if (_agent != null)
            {
                if (_agent.isOnNavMesh) _agent.isStopped = true;
                _agent.enabled = false;
            }

            foreach (var col in GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            GameAudio.Instance?.PlayEnemyDestroy();
            VfxPool.Instance?.SpawnBurst(transform.position + Vector3.up * 1.15f, Palette.EnemyCore, 14, 1.1f, 1.1f);
            SquadCoordinator.Instance?.Unregister(this);
            GameLoop.Instance?.NotifyEnemyDefeated(this, scoreValue);

            if (animator != null)
            {
                animator.SetBool("IsDead", true);
                if (animator.layerCount > 1) animator.SetLayerWeight(1, 0f);
                animator.SetTrigger("Death");
            }

            StartCoroutine(CleanupAfterDeathCoroutine());
        }

        IEnumerator CleanupAfterDeathCoroutine()
        {
            yield return new WaitForSeconds(2.2f);
            Destroy(gameObject);
        }
    }
}
