using System;
using IronVeil.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronVeil.Core
{
    /// <summary>
    /// Owns the authoritative game state and the side effects of that state: time scale,
    /// gameplay input gating, cursor capture and input clearing. Player, camera and HUD all
    /// read the state from here instead of keeping their own pause flags.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private PlayerInputReader input;
        [SerializeField] private GameState initialState = GameState.Booting;
        [SerializeField] private bool pauseOnFocusLoss = true;
        [SerializeField] private bool captureCursorInPlay = true;

        public GameState State { get; private set; } = GameState.Booting;

        public event Action<GameState> StateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[GameManager] A second GameManager was found in the scene. The duplicate is disabled.");
                enabled = false;
                return;
            }

            Instance = this;
            SettingsService.Load();

            if (input == null)
            {
                input = FindObjectOfType<PlayerInputReader>();
            }

            if (input == null)
            {
                Debug.LogError("[GameManager] No PlayerInputReader in the scene. Input gating cannot work.");
            }

            State = initialState;
        }

        private void Start()
        {
            SetState(GameState.Playing);
        }

        private void OnDisable()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            // Never leak a paused time scale into another scene.
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (input != null && input.ConsumePausePressed())
            {
                TogglePause();
            }
        }

        public void TogglePause()
        {
            SetState(State == GameState.Paused ? GameState.Playing : GameState.Paused);
        }

        public void SetState(GameState next)
        {
            if (State == next)
            {
                return;
            }

            State = next;
            ApplyState(next);
            StateChanged?.Invoke(next);
        }

        private void ApplyState(GameState state)
        {
            switch (state)
            {
                case GameState.Playing:
                    Time.timeScale = 1f;
                    if (input != null)
                    {
                        input.ClearAllInput();
                        input.SetGameplayEnabled(true);
                    }

                    SetCursorCaptured(captureCursorInPlay);
                    break;

                case GameState.Paused:
                    Time.timeScale = 0f;
                    if (input != null)
                    {
                        input.ClearAllInput();
                        input.SetGameplayEnabled(false);
                    }

                    SetCursorCaptured(false);
                    break;

                default:
                    Time.timeScale = 1f;
                    if (input != null)
                    {
                        input.SetGameplayEnabled(false);
                    }

                    SetCursorCaptured(false);
                    break;
            }
        }

        private void SetCursorCaptured(bool captured)
        {
            // Cursor capture is a desktop development convenience only.
            if (Application.isMobilePlatform)
            {
                return;
            }

            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                if (input != null)
                {
                    input.ClearAllInput();
                }

                if (pauseOnFocusLoss && State == GameState.Playing)
                {
                    SetState(GameState.Paused);
                }
            }
            else if (State == GameState.Playing)
            {
                // Re-apply capture on return; held keys from before the interruption are gone.
                SetCursorCaptured(captureCursorInPlay);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (input != null)
                {
                    input.ClearAllInput();
                }

                if (pauseOnFocusLoss && State == GameState.Playing)
                {
                    SetState(GameState.Paused);
                }
            }
        }
    }
}
