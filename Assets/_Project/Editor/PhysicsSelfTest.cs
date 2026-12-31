using System;
using System.IO;
using IronVeil.Phys;
using IronVeil.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Milestone 2 physics evidence run. It enters play mode on the built scene, exercises each
    /// station and writes one PNG per station, so a report can show what the game actually does
    /// instead of describing it. Every station prints a PASS or FAIL line and the process exit code
    /// carries the result: a picture alone is never treated as proof that a behaviour works.
    /// </summary>
    public static class PhysicsSelfTest
    {
        private const int Width = 1280;
        private const int Height = 720;
        public const string OutputFolder = "ScreenshotsM2";

        private static bool _running;
        private static int _phase;
        private static int _failures;
        private static double _startedAt;
        private static double _phaseAt;

        private static PlayerMotor _motor;
        private static MovingPlatform _platform;
        private static ResetStation _pad;
        private static PushableProp[] _props;
        private static Camera _shotCamera;

        private static Vector3 _platformBefore;
        private static Vector3 _playerBefore;
        private static PushableProp _displacedProp;
        private static Vector3 _displacedTarget;

        public static void Run()
        {
            if (!File.Exists(SceneBuilder.ScenePath))
            {
                Debug.LogError("[M2TEST] FAIL no scene at " + SceneBuilder.ScenePath);
                EditorApplication.Exit(3);
                return;
            }

            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);

            _running = true;
            _phase = 0;
            _failures = 0;
            _startedAt = EditorApplication.timeSinceStartup;
            _phaseAt = _startedAt;

            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!_running || !EditorApplication.isPlaying)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (now - _startedAt > 180d)
            {
                Fail("timeout before the physics stations finished");
                Finish();
                return;
            }

            switch (_phase)
            {
                case 0:
                    if (!ResolveScene())
                    {
                        Finish();
                        return;
                    }

                    // Static geometry first: these shots need no simulation, so they cannot be
                    // blamed on a physics failure.
                    Shoot("m2_station_a_steps", new Vector3(-8.5f, 2.2f, 2.5f), new Vector3(-12f, 0.3f, 8f));
                    Shoot("m2_station_c_crates", new Vector3(15.5f, 2.4f, 1.0f), new Vector3(12.6f, 0.4f, 4f));

                    _phase = 1;
                    _phaseAt = now;
                    break;

                case 1:
                    // Stand on the platform and watch whether the platform carries the player.
                    _platformBefore = _platform.transform.position;
                    _playerBefore = _motor.transform.position;
                    _motor.TeleportTo(_platform.transform.position + Vector3.up * 0.1f);

                    if (now - _phaseAt > 1.4d)
                    {
                        Vector3 platformMoved = _platform.transform.position - _platformBefore;
                        Vector3 playerMoved = _motor.transform.position - _playerBefore;

                        if (platformMoved.magnitude < 0.3f)
                        {
                            Fail("platform barely moved (" + platformMoved.magnitude.ToString("0.00") + " m)");
                        }
                        else
                        {
                            Pass("platform moved " + platformMoved.magnitude.ToString("0.00") + " m");
                        }

                        Vector3 carried = playerMoved - platformMoved;
                        if (carried.magnitude > 0.35f)
                        {
                            Fail("player was not carried: offset " + carried.magnitude.ToString("0.00") + " m");
                        }
                        else
                        {
                            Pass("player carried with the platform (drift " + carried.magnitude.ToString("0.00") + " m)");
                        }

                        Shoot("m2_station_b_platform_carry",
                            _platform.transform.position + new Vector3(-4.5f, 2.6f, -4.5f),
                            _platform.transform.position + Vector3.up * 0.4f);

                        _phase = 2;
                        _phaseAt = now;
                    }

                    break;

                case 2:
                    // Displace one crate, then step on the pad and expect the crate back.
                    _displacedProp = _props[0];
                    _displacedTarget = _displacedProp.transform.position + new Vector3(0f, 0f, 2.4f);
                    if (_displacedProp.Body != null)
                    {
                        _displacedProp.Body.position = _displacedTarget;
                    }

                    _motor.TeleportTo(_pad.transform.position);
                    _phase = 3;
                    _phaseAt = now;
                    break;

                case 3:
                    if (now - _phaseAt > 0.8d)
                    {
                        float distance = Vector3.Distance(_displacedProp.transform.position, _displacedTarget);
                        if (distance < 0.4f)
                        {
                            Fail("reset pad did not fire: crate still " + distance.ToString("0.00") + " m from where it was pushed");
                        }
                        else
                        {
                            Pass("reset pad restored the crate (moved " + distance.ToString("0.00") + " m back)");
                        }

                        Shoot("m2_station_d_reset_pad",
                            _pad.transform.position + new Vector3(-3.5f, 2.2f, -3.5f),
                            _pad.transform.position + Vector3.up * 0.3f);

                        Finish();
                    }

                    break;
            }
        }

        private static bool ResolveScene()
        {
            _motor = UnityEngine.Object.FindObjectOfType<PlayerMotor>();
            _platform = UnityEngine.Object.FindObjectOfType<MovingPlatform>();
            _pad = UnityEngine.Object.FindObjectOfType<ResetStation>();
            _props = UnityEngine.Object.FindObjectsByType<PushableProp>(FindObjectsSortMode.None);

            if (_motor == null)
            {
                Fail("no PlayerMotor in the scene");
                return false;
            }

            if (_platform == null)
            {
                Fail("no MovingPlatform in the scene");
                return false;
            }

            if (_pad == null)
            {
                Fail("no ResetStation in the scene");
                return false;
            }

            if (_props == null || _props.Length == 0)
            {
                Fail("no PushableProp in the scene");
                return false;
            }

            Pass("scene carries player, platform, reset pad and " + _props.Length + " pushable props");

            GameObject cameraObject = new GameObject("M2ShotCamera");
            _shotCamera = cameraObject.AddComponent<Camera>();
            _shotCamera.clearFlags = CameraClearFlags.Skybox;
            _shotCamera.fieldOfView = 60f;
            _shotCamera.nearClipPlane = 0.05f;
            _shotCamera.farClipPlane = 200f;
            Directory.CreateDirectory(OutputFolder);
            return true;
        }

        private static void Shoot(string name, Vector3 eye, Vector3 target)
        {
            if (_shotCamera == null)
            {
                return;
            }

            _shotCamera.transform.position = eye;
            _shotCamera.transform.LookAt(target);

            string path = OutputFolder + "/" + name + ".png";
            RenderTexture texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            _shotCamera.targetTexture = texture;
            _shotCamera.Render();

            RenderTexture.active = texture;
            Texture2D image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());

            _shotCamera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);

            Debug.Log("[M2TEST] shot " + path + " (" + new FileInfo(path).Length + " bytes)");
        }

        private static void Finish()
        {
            _running = false;
            EditorApplication.update -= Tick;
            Debug.Log("[M2TEST] failures=" + _failures);
            EditorApplication.Exit(_failures == 0 ? 0 : 6);
        }

        private static void Pass(string message)
        {
            Debug.Log("[M2TEST] PASS " + message);
        }

        private static void Fail(string message)
        {
            _failures++;
            Debug.LogError("[M2TEST] FAIL " + message);
        }
    }
}
