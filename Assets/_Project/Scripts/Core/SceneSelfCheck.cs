using System.Text;
using IronVeil.Input;
using IronVeil.Player;
using IronVeil.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IronVeil.Core
{
    /// <summary>
    /// Runtime wiring check. It reports what it found once at start so a build log shows whether
    /// the scene is actually assembled, instead of assuming that existing files mean a working game.
    /// </summary>
    public sealed class SceneSelfCheck : MonoBehaviour
    {
        [SerializeField] private bool runOnStart = true;
        [SerializeField] private bool logDetails = true;

        private void Start()
        {
            if (runOnStart)
            {
                Run();
            }
        }

        public bool Run()
        {
            StringBuilder report = new StringBuilder();
            int failures = 0;

            PlayerMotor motor = FindObjectOfType<PlayerMotor>();
            PlayerInputReader reader = FindObjectOfType<PlayerInputReader>();
            PlayerLook look = FindObjectOfType<PlayerLook>();
            PlayerCameraRig rig = FindObjectOfType<PlayerCameraRig>();
            VirtualJoystick joystick = FindObjectOfType<VirtualJoystick>();
            TouchLookArea lookArea = FindObjectOfType<TouchLookArea>();
            EventSystem eventSystem = FindObjectOfType<EventSystem>();
            Camera camera = Camera.main;

            failures += Check(report, motor != null, "PlayerMotor present");
            failures += Check(report, reader != null, "PlayerInputReader present");
            failures += Check(report, look != null, "PlayerLook present");
            failures += Check(report, rig != null, "PlayerCameraRig present");
            failures += Check(report, joystick != null, "VirtualJoystick present");
            failures += Check(report, lookArea != null, "TouchLookArea present");
            failures += Check(report, eventSystem != null, "EventSystem present");
            failures += Check(report, camera != null, "MainCamera tagged camera present");
            failures += Check(report, FindObjectsOfType<AudioListener>().Length == 1, "Exactly one AudioListener");
            failures += Check(report, FindObjectsOfType<GameManager>().Length == 1, "Exactly one GameManager");
            failures += Check(report, FindObjectsOfType<PlayerMotor>().Length == 1, "Exactly one PlayerMotor");

            report.AppendLine("[SELFCHECK] failures=" + failures);

            if (failures == 0)
            {
                Debug.Log(report.ToString());
            }
            else
            {
                Debug.LogError(report.ToString());
            }

            if (logDetails)
            {
                Debug.Log("[SELFCHECK] layers: " + LayerMask.LayerToName(0) + " scene objects=" + FindObjectsOfType<Transform>().Length);
            }

            return failures == 0;
        }

        private static int Check(StringBuilder report, bool condition, string label)
        {
            report.Append(condition ? "[SELFCHECK] PASS " : "[SELFCHECK] FAIL ").AppendLine(label);
            return condition ? 0 : 1;
        }
    }
}
