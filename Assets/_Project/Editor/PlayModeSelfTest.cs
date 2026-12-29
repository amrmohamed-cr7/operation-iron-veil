using System;
using IronVeil.Core;
using IronVeil.Input;
using IronVeil.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Runtime smoke test executed in play mode inside the editor (headless CI). It drives the
    /// real input API that the touch HUD uses, so a pass means the chain
    /// input reader -> motor -> CharacterController actually moves the player.
    /// Results are printed as [SELFTEST] lines and the process exit code reflects the outcome.
    /// </summary>
    public static class PlayModeSelfTest
    {
        private static double _startTime;
        private static int _phase;
        private static double _phaseTime;
        private static int _failures;
        private static bool _running;

        private static PlayerMotor _motor;
        private static PlayerInputReader _input;
        private static PlayerLook _look;
        private static Vector3 _startPosition;
        private static float _startYaw;

        public static void Run()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);

            _running = true;
            _phase = 0;
            _failures = 0;
            _startTime = EditorApplication.timeSinceStartup;
            _phaseTime = _startTime;

            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!_running)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;

            if (now - _startTime > 240d)
            {
                Fail("timeout before the test completed");
                Finish();
                return;
            }

            if (!EditorApplication.isPlaying)
            {
                return;
            }

            switch (_phase)
            {
                case 0:
                    _motor = UnityEngine.Object.FindObjectOfType<PlayerMotor>();
                    _input = UnityEngine.Object.FindObjectOfType<PlayerInputReader>();
                    _look = UnityEngine.Object.FindObjectOfType<PlayerLook>();

                    if (_motor == null || _input == null || _look == null)
                    {
                        Fail("player, input reader or look controller missing in play mode");
                        Finish();
                        return;
                    }

                    GameManager manager = UnityEngine.Object.FindObjectOfType<GameManager>();
                    if (manager == null || manager.State != GameState.Playing)
                    {
                        Fail("game state is not Playing at start");
                    }
                    else
                    {
                        Pass("game state Playing at start");
                    }

                    _startPosition = _motor.transform.position;
                    _phase = 1;
                    _phaseTime = now;
                    break;

                case 1:
                    _input.SetTouchMove(101, Vector2.up);

                    if (now - _phaseTime > 1.2d)
                    {
                        _input.ReleaseTouchMove(101);
                        float moved = Vector3.Distance(_motor.transform.position, _startPosition);

                        if (moved < 0.6f)
                        {
                            Fail("forward movement only " + moved.ToString("0.00") + " m");
                        }
                        else
                        {
                            Pass("forward movement " + moved.ToString("0.00") + " m");
                        }

                        if (_motor.IsGrounded)
                        {
                            Pass("player grounded after movement");
                        }
                        else
                        {
                            Fail("player not grounded after movement");
                        }

                        _phase = 2;
                        _phaseTime = now;
                    }

                    break;

                case 2:
                    _startYaw = _look.Yaw;
                    _input.BeginTouchLook(102);
                    _input.AddTouchLook(102, new Vector2(400f, 0f));
                    _phase = 3;
                    _phaseTime = now;
                    break;

                case 3:
                    if (now - _phaseTime > 0.15d)
                    {
                        _input.EndTouchLook(102);
                        float delta = Mathf.Abs(Mathf.DeltaAngle(_startYaw, _look.Yaw));

                        if (delta < 5f)
                        {
                            Fail("look produced " + delta.ToString("0.0") + " degrees of yaw");
                        }
                        else
                        {
                            Pass("look produced " + delta.ToString("0.0") + " degrees of yaw");
                        }

                        _motor.TeleportTo(new Vector3(0f, 0.1f, 10f));
                        _phase = 4;
                        _phaseTime = now;
                    }

                    break;

                case 4:
                    _input.SetTouchCrouch(103, true);

                    if (now - _phaseTime > 0.5d)
                    {
                        if (_motor.IsCrouching)
                        {
                            Pass("crouch engaged");
                        }
                        else
                        {
                            Fail("crouch did not engage");
                        }

                        _input.SetTouchCrouch(103, false);
                        _phase = 5;
                        _phaseTime = now;
                    }

                    break;

                case 5:
                    if (now - _phaseTime > 0.7d)
                    {
                        if (_motor.IsCrouching)
                        {
                            Pass("standing blocked under the low ceiling");
                        }
                        else
                        {
                            Fail("player stood up under a low ceiling");
                        }

                        Finish();
                    }

                    break;
            }
        }

        private static void Finish()
        {
            _running = false;
            EditorApplication.update -= Tick;
            Debug.Log("[SELFTEST] failures=" + _failures);
            EditorApplication.Exit(_failures == 0 ? 0 : 5);
        }

        private static void Pass(string message)
        {
            Debug.Log("[SELFTEST] PASS " + message);
        }

        private static void Fail(string message)
        {
            _failures++;
            Debug.LogError("[SELFTEST] FAIL " + message);
        }
    }
}
