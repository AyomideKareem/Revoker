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

    public enum AlertLevel
    {
        Unaware,
        Suspicious,
        Combat
    }

    public enum TacticalState
    {
        Patrol,
        Investigate,
        Engage,
        Flank,
        SeekCover,
        ReloadCover,
        Search
    }

    /// <summary>
    /// Zone-aware NavMesh tactical squad AI with gradual awareness (Unaware -> Suspicious -> Combat -> Search),
    /// stealth backstab vulnerability, cover-seeking, flanking, attacker throttling, and wall-safe gunfire.
    /// </summary>
    public class EnemyTarget : MonoBehaviour, IDamageable
    {
        [Header("Squad & Role")]
        public string squadId = "Citadel";
        public EnemyRole role = EnemyRole.Rifleman;
        public EnemyBehavior behavior = EnemyBehavior.PatrolStrafe;
        public float maxHealth = 85f;
        public int scoreValue = 150;

        [Header("Tactical Movement")]
        public float strafeDistance = 5.5f;
        public float moveSpeed = 3.8f;
        public float sprintSpeed = 5.5f;
        public float preferredRange = 14f;

        [Header("Combat & Perception")]
        public bool canShoot = true;
        public float fireCooldown = 2.2f;
        public int burstCount = 3;
        public float burstInterval = 0.13f;
        public int magazineSize = 15;
        public float reloadDuration = 1.6f;
        public float bulletSpeed = 48f;
        public float bulletDamage = 6f;
        public float bulletSpreadDegrees = 2.8f;
        public float sightRange = 30f;
        public float leadPredictionFactor = 0.40f;
        public Mesh bulletMesh;

        [Header("Range Target Mode")]
        public bool passiveRangeTarget;
        public float patrolHalfSpan = 6.5f;
        public Vector3 patrolAxis = Vector3.right;
        public float passiveMoveSpeed = 2.6f;

        [Header("Sniper Duel Mode")]
        public bool isSniperDuelist;
        public float sniperAimTime = 1.75f;
        public float sniperPostShotDuckTime = 1.15f;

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
        public AlertLevel CurrentAlertLevel => _alertLevel;
        public float Awareness => _awareness;
        public float LastDamagedTime { get; private set; } = -99f;
        public Vector3 OverheadAnchorPosition => transform.position + Vector3.up * (_isCrouching ? 1.72f : 2.18f);
        public Vector3 CenterMassPosition => transform.position + Vector3.up * (_isCrouching ? 0.95f : 1.35f);

        NavMeshAgent _agent;
        AudioSource _gunAudio;
        Vector3 _spawnPos;
        Vector3 _lastKnownPlayerPos;
        float _lastDirectSightTime = -999f;
        float _awareness;
        float _searchTimer;
        AlertLevel _alertLevel = AlertLevel.Unaware;
        float _decisionTimer;
        float _fireTimer;
        float _reloadTimer;
        int _ammoInMag;
        bool _isCrouching;
        bool _isFiringBurst;
        float _flashTimer;
        float _smoothMoveX;
        float _smoothMoveZ;
        TacticalState _state = TacticalState.Patrol;
        int _passiveDir = 1;
        float _passivePauseTimer;
        bool _hasTakenDamage;
        bool _lastHitCrit;
        bool _lastHitMelee;
        bool _lastHitStealth;
        bool _nextHitIsMelee;
        bool _nextHitIsStealth;

        Transform _handAttachR;
        Transform _handAttachL;
        Renderer[] _renderers;
        MaterialPropertyBlock _flashBlock;
        Coroutine _flashRoutine;
        readonly RaycastHit[] _losHits = new RaycastHit[16];

        GameObject _sniperGlintGo;
        Renderer _sniperGlintRenderer;
        LineRenderer _sniperLaser;
        float _sniperAimProgress;
        float _sniperDuckTimer;
        Vector3 _sniperLaserAimPoint;

        public void ApplyRoleProfile(EnemyRole assignedRole)
        {
            role = assignedRole;
            switch (role)
            {
                case EnemyRole.Rifleman:
                    maxHealth = 85f; scoreValue = 150;
                    moveSpeed = 3.8f; sprintSpeed = 5.4f; preferredRange = 15f;
                    sightRange = 30f; burstCount = 3; magazineSize = 15;
                    bulletSpeed = 48f; bulletDamage = 6f; bulletSpreadDegrees = 2.8f; leadPredictionFactor = 0.40f;
                    break;
                case EnemyRole.Flanker:
                    maxHealth = 75f; scoreValue = 175;
                    moveSpeed = 4.4f; sprintSpeed = 6.2f; preferredRange = 10f;
                    sightRange = 28f; burstCount = 4; magazineSize = 16;
                    bulletSpeed = 46f; bulletDamage = 5.5f; bulletSpreadDegrees = 3.4f; leadPredictionFactor = 0.44f;
                    break;
                case EnemyRole.Marksman:
                    maxHealth = 70f; scoreValue = 225;
                    moveSpeed = 3.2f; sprintSpeed = 4.6f; preferredRange = 26f;
                    sightRange = 48f; burstCount = 2; fireCooldown = 2.6f; magazineSize = 10;
                    bulletSpeed = 64f; bulletDamage = 10f; bulletSpreadDegrees = 1.4f; leadPredictionFactor = 0.55f;
                    break;
                case EnemyRole.Heavy:
                    maxHealth = 145f; scoreValue = 250;
                    moveSpeed = 3.0f; sprintSpeed = 4.2f; preferredRange = 16f;
                    sightRange = 30f; burstCount = 5; burstInterval = 0.11f; magazineSize = 25;
                    bulletSpeed = 46f; bulletDamage = 6f; bulletSpreadDegrees = 3.6f; leadPredictionFactor = 0.34f;
                    break;
            }
        }

        public bool IsVulnerableToBackstab(Vector3 attackerForward)
        {
            if (_alertLevel != AlertLevel.Combat) return true;
            Vector3 flatAtk = new Vector3(attackerForward.x, 0f, attackerForward.z).normalized;
            return Vector3.Dot(transform.forward, flatAtk) > 0.35f;
        }

        void Awake()
        {
            CurrentHealth = maxHealth;
            _ammoInMag = magazineSize;
            _spawnPos = transform.position;
            if (passiveRangeTarget)
            {
                canShoot = false;
                _passiveDir = Random.value > 0.5f ? 1 : -1;
            }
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
            if (isSniperDuelist) BuildSniperTelegraphRig();
        }

        void BuildSniperTelegraphRig()
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");

            _sniperGlintGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _sniperGlintGo.name = "SniperScopeGlint";
            _sniperGlintGo.transform.SetParent(transform, false);
            var glintCol = _sniperGlintGo.GetComponent<Collider>();
            if (glintCol != null) Destroy(glintCol);
            _sniperGlintRenderer = _sniperGlintGo.GetComponent<Renderer>();
            if (_sniperGlintRenderer != null && shader != null)
            {
                var glintMat = new Material(shader);
                glintMat.color = new Color(1f, 0.94f, 0.72f, 0.95f);
                _sniperGlintRenderer.sharedMaterial = glintMat;
                _sniperGlintRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _sniperGlintRenderer.receiveShadows = false;
            }
            _sniperGlintGo.SetActive(false);

            var laserGo = new GameObject("SniperLaser");
            laserGo.transform.SetParent(transform, false);
            _sniperLaser = laserGo.AddComponent<LineRenderer>();
            _sniperLaser.positionCount = 2;
            _sniperLaser.useWorldSpace = true;
            _sniperLaser.startWidth = 0.026f;
            _sniperLaser.endWidth = 0.012f;
            _sniperLaser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _sniperLaser.receiveShadows = false;
            if (shader != null)
                _sniperLaser.sharedMaterial = new Material(shader);
            _sniperLaser.enabled = false;
        }

        void HideSniperTelegraph()
        {
            _sniperAimProgress = 0f;
            if (_sniperGlintGo != null && _sniperGlintGo.activeSelf)
                _sniperGlintGo.SetActive(false);
            if (_sniperLaser != null && _sniperLaser.enabled)
                _sniperLaser.enabled = false;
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
            if (_gunAudio != null && GameAudio.Instance != null)
            {
                if (isSniperDuelist && GameAudio.Instance.SniperCrackClip != null)
                {
                    _gunAudio.clip = GameAudio.Instance.SniperCrackClip;
                    _gunAudio.spatialBlend = 0.82f;
                    _gunAudio.maxDistance = 145f;
                    _gunAudio.rolloffMode = AudioRolloffMode.Linear;
                }
                else if (_gunAudio.clip == null)
                {
                    _gunAudio.clip = GameAudio.Instance.ShootClip;
                }
            }
        }

        public void ReceiveSquadAlert(Vector3 position, bool isDirectCombatShout)
        {
            if (!IsAlive || passiveRangeTarget) return;
            _lastKnownPlayerPos = position;

            if (isDirectCombatShout)
            {
                _awareness = 1f;
                _alertLevel = AlertLevel.Combat;
                _lastDirectSightTime = Mathf.Max(_lastDirectSightTime, Time.time - 1.5f);
                if (_state == TacticalState.Patrol || _state == TacticalState.Search)
                {
                    _state = TacticalState.Investigate;
                    SetDestinationSafe(position, sprintSpeed);
                }
            }
            else if (_alertLevel != AlertLevel.Combat)
            {
                // Gunshot heard nearby -> become Suspicious & investigate cautiously (no instant wallhack)
                _awareness = Mathf.Clamp(_awareness + 0.55f, 0.35f, 0.92f);
                _alertLevel = AlertLevel.Suspicious;
                _searchTimer = 6f;
                if (_state == TacticalState.Patrol)
                {
                    _state = TacticalState.Investigate;
                    SetDestinationSafe(position, moveSpeed * 0.9f);
                }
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

            if (passiveRangeTarget)
            {
                UpdatePassiveRangeTarget(dt);
                return;
            }

            if (_sniperDuckTimer > 0f) _sniperDuckTimer -= dt;

            var player = GameLoop.Instance != null ? GameLoop.Instance.Player : null;
            bool hasSight = UpdatePerception(player, dt);

            _decisionTimer -= dt;
            if (_decisionTimer <= 0f)
            {
                _decisionTimer = Random.Range(0.32f, 0.48f);
                EvaluateTacticalState(player, hasSight);
            }

            UpdateFacingAndAnimation(player, hasSight, dt);
            UpdateCombat(player, hasSight, dt);
            if (isSniperDuelist) UpdateSniperTelegraph(player, hasSight, dt);
        }

        void UpdateSniperTelegraph(FPSController player, bool hasSight, float dt)
        {
            bool active = canShoot && player != null && hasSight && _alertLevel == AlertLevel.Combat
                && _sniperDuckTimer <= 0f && _state != TacticalState.ReloadCover
                && _ammoInMag > 0 && !_isFiringBurst && _fireTimer <= sniperAimTime + 0.15f;

            if (!active)
            {
                HideSniperTelegraph();
                return;
            }

            float aimWindow = Mathf.Max(0.25f, sniperAimTime);
            _sniperAimProgress = Mathf.Clamp01(1f - (_fireTimer / aimWindow));

            Vector3 opticPos = GetSafeFireOrigin() + transform.forward * 0.36f + transform.right * 0.08f;
            Vector3 desiredTarget = player.transform.position + Vector3.up * 1.12f;
            if (_sniperLaser != null && !_sniperLaser.enabled)
                _sniperLaserAimPoint = desiredTarget + transform.right * Random.Range(-1.2f, 1.2f);

            float trackSpeed = Mathf.Lerp(4.5f, 12f, _sniperAimProgress);
            _sniperLaserAimPoint = Vector3.Lerp(_sniperLaserAimPoint, desiredTarget, Mathf.Clamp01(dt * trackSpeed));

            if (_sniperGlintGo != null)
            {
                if (!_sniperGlintGo.activeSelf) _sniperGlintGo.SetActive(true);
                _sniperGlintGo.transform.position = opticPos;
                var cam = Camera.main;
                if (cam != null)
                {
                    _sniperGlintGo.transform.LookAt(cam.transform.position);
                    float distToCam = Vector3.Distance(opticPos, cam.transform.position);
                    float pulse = _sniperAimProgress > 0.72f ? (0.85f + 0.25f * Mathf.Sin(Time.time * 36f)) : 1f;
                    float scale = Mathf.Clamp(distToCam * 0.012f, 0.24f, 1.15f) * (0.55f + 0.75f * _sniperAimProgress) * pulse;
                    _sniperGlintGo.transform.localScale = Vector3.one * scale;
                }
            }

            if (_sniperLaser != null)
            {
                if (!_sniperLaser.enabled) _sniperLaser.enabled = true;
                Vector3 delta = _sniperLaserAimPoint - opticPos;
                float dist = delta.magnitude;
                Vector3 endPt = _sniperLaserAimPoint;
                if (dist > 0.05f)
                {
                    int hits = Physics.RaycastNonAlloc(opticPos, delta / dist, _losHits, dist, ~0, QueryTriggerInteraction.Ignore);
                    float bestDist = dist;
                    for (int i = 0; i < hits; i++)
                    {
                        var h = _losHits[i];
                        if (h.collider == null || h.collider.GetComponentInParent<EnemyTarget>() != null) continue;
                        if (h.distance < bestDist)
                        {
                            bestDist = h.distance;
                            endPt = h.point;
                        }
                    }
                }

                _sniperLaser.SetPosition(0, opticPos);
                _sniperLaser.SetPosition(1, endPt);
                Color laserCol = Color.Lerp(new Color(1f, 0.64f, 0.23f, 0.35f), new Color(1f, 0.14f, 0.14f, 0.85f), _sniperAimProgress);
                _sniperLaser.startColor = laserCol;
                _sniperLaser.endColor = new Color(laserCol.r, laserCol.g, laserCol.b, laserCol.a * 0.45f);
            }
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

        bool UpdatePerception(FPSController player, float dt)
        {
            if (player == null) return false;

            Vector3 safeOrigin = GetSafeFireOrigin();
            Vector3 target = player.transform.position + Vector3.up * 1.15f;
            Vector3 delta = target - safeOrigin;
            float dist = delta.magnitude;

            bool canSee = false;
            if (dist <= sightRange)
            {
                Vector3 flatDir = new Vector3(delta.x, 0f, delta.z).normalized;
                float dot = Vector3.Dot(transform.forward, flatDir);

                // In Combat, wider 160-deg awareness; Unaware/Suspicious uses 115-deg vision cone
                bool inVisionCone = _alertLevel == AlertLevel.Combat ? (dot > 0.15f || dist < 10f) : (dot > 0.53f);
                // Sprinting loudly right behind an enemy (<4m) alerts them, walking/crouching behind does NOT!
                bool heardFootstepsBehind = dist < 4.0f && player.CurrentHorizontalSpeed > 5.5f;

                if ((inVisionCone || heardFootstepsBehind) && HasClearLineOfSight(safeOrigin, target))
                    canSee = true;
            }

            if (canSee)
            {
                _lastKnownPlayerPos = player.transform.position;
                _lastDirectSightTime = Time.time;

                float distFactor = isSniperDuelist
                    ? (dist < 14f ? 1.8f : (dist < 45f ? 0.65f : 0.38f))
                    : (dist < 6f ? 2.8f : (dist < 18f ? 0.90f : 0.42f));
                float stealthMul = (player.IsCrouching || player.IsSliding) ? 0.55f : 1f;
                float roleMul = role == EnemyRole.Marksman ? 1.3f : 1f;
                _awareness = Mathf.Min(1f, _awareness + distFactor * stealthMul * roleMul * dt);

                if (_awareness >= 1f)
                {
                    if (_alertLevel != AlertLevel.Combat)
                    {
                        _alertLevel = AlertLevel.Combat;
                        SquadCoordinator.Instance?.ReportPlayerSpotted(player.transform.position, this);
                    }
                    else
                    {
                        // Keep same-squad intel fresh while actively in sight
                        SquadCoordinator.Instance?.ReportPlayerSpotted(player.transform.position, this);
                    }
                }
                else if (_awareness >= 0.25f && _alertLevel == AlertLevel.Unaware)
                {
                    _alertLevel = AlertLevel.Suspicious;
                    _searchTimer = 5f;
                }
                return _alertLevel == AlertLevel.Combat;
            }

            // Not currently seeing player -> de-escalate cleanly over time
            float unseenSec = Time.time - _lastDirectSightTime;
            if (_alertLevel == AlertLevel.Combat && unseenSec > 6.5f)
            {
                _alertLevel = AlertLevel.Suspicious;
                _state = TacticalState.Search;
                _searchTimer = 5.5f;
                SquadCoordinator.Instance?.ReleaseAttackSlot(this);
            }
            else if (_alertLevel == AlertLevel.Suspicious)
            {
                _searchTimer -= dt;
                if (_searchTimer <= 0f)
                {
                    _awareness = Mathf.MoveTowards(_awareness, 0f, 0.35f * dt);
                    if (_awareness <= 0.05f)
                    {
                        _awareness = 0f;
                        _alertLevel = AlertLevel.Unaware;
                        _state = TacticalState.Patrol;
                    }
                }
            }
            else if (_alertLevel == AlertLevel.Unaware && _awareness > 0f)
            {
                _awareness = Mathf.MoveTowards(_awareness, 0f, 0.25f * dt);
            }

            return false;
        }

        void EvaluateTacticalState(FPSController player, bool hasCombatSight)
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
                _state = hasCombatSight ? TacticalState.Engage : TacticalState.Search;
            }

            // 1b. Sniper bolt-rechamber duck behind cover
            if (isSniperDuelist && _sniperDuckTimer > 0f)
            {
                _isCrouching = true;
                StopAgent();
                return;
            }

            // 2. Need reload -> seek cover
            if (_ammoInMag <= 0 && _alertLevel == AlertLevel.Combat)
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

            // 3. Active Combat with direct sight
            if (hasCombatSight)
            {
                _isCrouching = false;
                float distToPlayer = Vector3.Distance(transform.position, player.transform.position);

                if (role == EnemyRole.Marksman)
                {
                    _state = TacticalState.Engage;
                    Vector3 side = transform.right * (Random.value > 0.5f ? 2.4f : -2.4f);
                    if (NavMesh.SamplePosition(_spawnPos + side, out var hit, 2.2f, NavMesh.AllAreas)
                        && (!isSniperDuelist || Mathf.Abs(hit.position.y - _spawnPos.y) < 0.85f))
                        SetDestinationSafe(hit.position, moveSpeed);
                }
                else if (role == EnemyRole.Flanker && distToPlayer > 7f)
                {
                    _state = TacticalState.Flank;
                    int flankSide = SquadCoordinator.Instance != null ? SquadCoordinator.Instance.GetAssignedFlankSide(this) : 1;
                    if (flankSide == 0) flankSide = Random.value > 0.5f ? 1 : -1;
                    Vector3 flankPt = player.transform.position + player.transform.right * (flankSide * 8f) - player.transform.forward * 2f;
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
                        Vector3 advance = player.transform.position + player.transform.right * (slot * 5f);
                        SetDestinationSafe(advance, sprintSpeed);
                    }
                    else
                    {
                        Vector3 strafeTarget = transform.position + transform.right * ((slot != 0 ? slot : (Random.value > 0.5f ? 1 : -1)) * Random.Range(2.5f, 4.5f));
                        if (NavMesh.SamplePosition(strafeTarget, out var hit, 4f, NavMesh.AllAreas))
                            SetDestinationSafe(hit.position, moveSpeed);
                    }
                }
                return;
            }

            // 4. Suspicious or Searching last known spot (localized — NO map-wide chase!)
            if (_alertLevel == AlertLevel.Combat || _alertLevel == AlertLevel.Suspicious)
            {
                _isCrouching = false;
                if (role != EnemyRole.Marksman)
                {
                    _state = _alertLevel == AlertLevel.Combat ? TacticalState.Investigate : TacticalState.Search;
                    float spd = _alertLevel == AlertLevel.Combat ? sprintSpeed * 0.9f : moveSpeed * 0.85f;
                    if (_agent != null && _agent.isOnNavMesh && (!_agent.hasPath || _agent.remainingDistance < 1.1f))
                    {
                        Vector3 targetPos = _lastKnownPlayerPos;
                        if (SquadCoordinator.Instance != null && SquadCoordinator.Instance.TryGetSquadIntel(squadId, out var sqPos))
                            targetPos = sqPos;
                        SetDestinationSafe(targetPos, spd);
                    }
                }
                return;
            }

            // 5. Calm sector Patrol (Unaware)
            _state = TacticalState.Patrol;
            _isCrouching = false;
            if (_agent != null && _agent.isOnNavMesh && (!_agent.hasPath || _agent.remainingDistance < 0.8f))
            {
                Vector2 rnd = Random.insideUnitCircle * strafeDistance;
                Vector3 patrolTarget = _spawnPos + new Vector3(rnd.x, 0f, rnd.y);
                if (NavMesh.SamplePosition(patrolTarget, out var hit, 4f, NavMesh.AllAreas))
                    SetDestinationSafe(hit.position, moveSpeed * 0.55f);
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

        void UpdatePassiveRangeTarget(float dt)
        {
            Vector3 axis = patrolAxis.sqrMagnitude > 0.001f ? patrolAxis.normalized : Vector3.right;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.001f) axis = Vector3.right;
            axis.Normalize();

            if (_passivePauseTimer > 0f)
            {
                _passivePauseTimer -= dt;
                StopAgent();
            }
            else if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                Vector3 goal = _spawnPos + axis * (_passiveDir * patrolHalfSpan);
                if (!_agent.hasPath || _agent.remainingDistance < 0.65f)
                {
                    if (_agent.hasPath && _agent.remainingDistance < 0.65f)
                    {
                        _passiveDir = -_passiveDir;
                        _passivePauseTimer = Random.Range(0.35f, 0.90f);
                        StopAgent();
                    }
                    else
                    {
                        SetDestinationSafe(goal, passiveMoveSpeed);
                    }
                }
            }

            UpdateFacingAndAnimation(null, false, dt);
        }

        void UpdateFacingAndAnimation(FPSController player, bool hasCombatSight, float dt)
        {
            if (_reloadTimer > 0f) _reloadTimer -= dt;

            Vector3 lookDir = Vector3.zero;
            if (hasCombatSight && player != null)
                lookDir = player.transform.position - transform.position;
            else if (_alertLevel == AlertLevel.Suspicious)
                lookDir = _lastKnownPlayerPos - transform.position;
            else if (_agent != null && _agent.velocity.sqrMagnitude > 0.15f)
                lookDir = _agent.velocity;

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

        void UpdateCombat(FPSController player, bool hasCombatSight, float dt)
        {
            if (!canShoot || player == null || _isFiringBurst || _state == TacticalState.ReloadCover || _ammoInMag <= 0)
                return;

            _fireTimer -= dt;
            if (_fireTimer > 0f || !hasCombatSight || _alertLevel != AlertLevel.Combat)
                return;

            // Respect squad attacker slot limit so combat stays readable
            if (SquadCoordinator.Instance != null && !SquadCoordinator.Instance.TryClaimAttackSlot(this))
            {
                _fireTimer = 0.45f;
                return;
            }

            StartCoroutine(FireBurstCoroutine(player));
        }

        IEnumerator FireBurstCoroutine(FPSController player)
        {
            _isFiringBurst = true;
            if (isSniperDuelist) HideSniperTelegraph();
            int shots = Mathf.Min(burstCount, _ammoInMag);
            for (int i = 0; i < shots && IsAlive; i++)
            {
                if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                    break;

                Vector3 safeOrigin = GetSafeFireOrigin();
                Vector3 rawTarget = player.transform.position + Vector3.up * 1.15f;
                if (!HasClearLineOfSight(safeOrigin, rawTarget))
                    break;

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
            if (isSniperDuelist) _sniperDuckTimer = sniperPostShotDuckTime;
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

        public void MarkNextHitAsMelee(bool isStealth)
        {
            _nextHitIsMelee = true;
            _nextHitIsStealth = isStealth;
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, bool isCritical)
        {
            if (!IsAlive) return;

            LastDamagedTime = Time.time;
            bool firstHit = !_hasTakenDamage;
            _hasTakenDamage = true;
            _lastHitCrit = isCritical;
            _lastHitMelee = _nextHitIsMelee;
            _lastHitStealth = _nextHitIsStealth;
            _nextHitIsMelee = false;
            _nextHitIsStealth = false;

            CurrentHealth -= amount;
            animator?.SetTrigger("Hit");
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(HitFeedbackCoroutine());

            if (CurrentHealth <= 0f)
            {
                Die(firstHit);
                return;
            }

            if (passiveRangeTarget) return;

            // Survived hit -> immediately snap to Combat and alert same-squad mates
            var player = GameLoop.Instance != null ? GameLoop.Instance.Player : null;
            if (player != null)
            {
                _awareness = 1f;
                _alertLevel = AlertLevel.Combat;
                _lastKnownPlayerPos = player.transform.position;
                _lastDirectSightTime = Time.time;
                SquadCoordinator.Instance?.ReportPlayerSpotted(player.transform.position, this);

                if (CurrentHealth < maxHealth * 0.5f && _state != TacticalState.SeekCover && _state != TacticalState.ReloadCover)
                {
                    if (TryFindCoverPoint(player.transform.position, out Vector3 coverPt))
                    {
                        _state = TacticalState.SeekCover;
                        SetDestinationSafe(coverPt, sprintSpeed);
                    }
                }
            }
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

        void Die(bool wasOneShot)
        {
            IsAlive = false;
            HideSniperTelegraph();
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

            var player = GameLoop.Instance != null ? GameLoop.Instance.Player : null;
            float dist = player != null ? Vector3.Distance(player.transform.position, transform.position) : 0f;
            float playerHp = player != null ? player.CurrentHealth : 100f;
            var ctx = new KillContext
            {
                isHeadshot = _lastHitCrit && !_lastHitMelee,
                isMelee = _lastHitMelee,
                isStealthBackstab = _lastHitStealth,
                isOneShot = wasOneShot,
                distance = dist,
                whileSliding = player != null && player.IsRecentlySliding,
                playerHealth = playerHp,
                targetRole = role
            };
            GameLoop.Instance?.NotifyEnemyDefeated(this, scoreValue, ctx);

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
