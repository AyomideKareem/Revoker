using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Revoker
{
    public enum RunState
    {
        Ready,
        Running,
        Paused,
        Won,
        Lost
    }

    /// <summary>
    /// Single owner of run state, target count, score, and scene transitions.
    /// </summary>
    public class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        [Header("Mode")]
        public bool isTitleScene;
        public string nextSceneName = "";

        public RunState State { get; private set; } = RunState.Ready;
        public FPSController Player { get; private set; }
        public WeaponSystem Weapon { get; private set; }
        public int EnemiesTotal { get; private set; }
        public int EnemiesRemaining => _enemies.Count;
        public IReadOnlyCollection<EnemyTarget> ActiveEnemies => _enemies;
        public int EnemiesDefeated { get; private set; }
        public int Score { get; private set; }
        public float ElapsedSeconds { get; private set; }

        public event Action<RunState> StateChanged;
        public event Action<int, int, int> ProgressChanged;

        readonly HashSet<EnemyTarget> _enemies = new HashSet<EnemyTarget>();

        void Awake()
        {
            Instance = this;
            GameAudio.EnsureExists();
            VfxPool.EnsureExists();
            SquadCoordinator.EnsureExists();
            MedalSystem.EnsureExists();
            RevokerOverdrive.EnsureExists();
            Player = FindAnyObjectByType<FPSController>();
            Weapon = FindAnyObjectByType<WeaponSystem>();
            foreach (var enemy in FindObjectsByType<EnemyTarget>())
                RegisterEnemy(enemy);
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (!isTitleScene)
                StartRun();
            else
                SetState(RunState.Ready);
        }

        void Update()
        {
            if (isTitleScene) return;

            var kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
            {
                if (State == RunState.Running) Pause();
                else if (State == RunState.Paused) Resume();
            }

            if (State == RunState.Running)
                ElapsedSeconds += Time.deltaTime;
        }

        public void RegisterEnemy(EnemyTarget enemy)
        {
            if (enemy == null) return;
            if (_enemies.Add(enemy))
            {
                EnemiesTotal = Mathf.Max(EnemiesTotal, _enemies.Count);
                ProgressChanged?.Invoke(EnemiesRemaining, EnemiesTotal, Score);
            }
        }

        public void AddBonusScore(int bonus)
        {
            if (bonus <= 0) return;
            Score += bonus;
            ProgressChanged?.Invoke(EnemiesRemaining, EnemiesTotal, Score);
        }

        public void NotifyEnemyDefeated(EnemyTarget enemy, int points, KillContext? ctx = null)
        {
            _enemies.Remove(enemy);
            EnemiesDefeated++;
            Score += points;
            ProgressChanged?.Invoke(EnemiesRemaining, EnemiesTotal, Score);
            if (GameShell.Instance != null)
            {
                string targetLabel = enemy != null ? enemy.name.Replace("_", " ").ToUpperInvariant() : "HOSTILE";
                GameShell.Instance.PushKillFeed(targetLabel, points);
                GameShell.Instance.ShowBannerToast($"+{points}  HOSTILE ELIMINATED", Palette.MilBrass);
            }

            if (ctx.HasValue && MedalSystem.Instance != null)
                MedalSystem.Instance.EvaluateKill(ctx.Value);

            bool highVal = ctx.HasValue && (ctx.Value.isHeadshot || ctx.Value.isStealthBackstab || ctx.Value.targetRole == EnemyRole.Heavy);
            RevokerOverdrive.Instance?.AddKillCharge(highVal);

            if (State == RunState.Running && _enemies.Count == 0)
                Win();
        }

        public void StartRun()
        {
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
            SetCursorLocked(!isTitleScene);
            SetState(RunState.Running);
            ProgressChanged?.Invoke(EnemiesRemaining, EnemiesTotal, Score);
        }

        public void Pause()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 0f;
            GameAudio.Ducked = true;
            SetCursorLocked(false);
            SetState(RunState.Paused);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
            SetCursorLocked(true);
            SetState(RunState.Running);
        }

        public void Win()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
            SetCursorLocked(false);
            GameAudio.Instance?.PlayMilestone();
            SetState(RunState.Won);
        }

        public void Lose()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
            SetCursorLocked(false);
            SetState(RunState.Lost);
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void LoadNextLevel()
        {
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
            if (!string.IsNullOrEmpty(nextSceneName))
                SceneManager.LoadScene(nextSceneName);
            else
                SceneManager.LoadScene("Menu");
        }

        public void ReturnToMenu()
        {
            Time.timeScale = 1f;
            GameAudio.Ducked = false;
            SetCursorLocked(false);
            SceneManager.LoadScene("Menu");
        }

        void SetState(RunState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
