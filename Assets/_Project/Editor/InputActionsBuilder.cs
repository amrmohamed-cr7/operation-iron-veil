using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Generates the Input Actions asset from code so the bindings are reviewable in the
    /// repository and reproducible in CI. Gameplay and UI maps are kept separate: the gameplay
    /// map is gated by the game state, the UI map (pause) stays available while paused.
    /// </summary>
    public static class InputActionsBuilder
    {
        public const string AssetPath = "Assets/_Project/Settings/IronVeilInput.inputactions";

        public static InputActionAsset EnsureInputAsset()
        {
            InputActionAsset existing = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            if (existing != null)
            {
                return existing;
            }

            string folder = Path.GetDirectoryName(AssetPath);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "IronVeilInput";

            InputActionMap gameplay = asset.AddActionMap("Gameplay");

            InputAction move = gameplay.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            InputAction look = gameplay.AddAction("Look", InputActionType.Value);
            look.AddBinding("<Mouse>/delta");
            look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=6,y=6)");

            InputAction sprint = gameplay.AddAction("Sprint", InputActionType.Button);
            sprint.AddBinding("<Keyboard>/leftShift");
            sprint.AddBinding("<Gamepad>/leftStickPress");

            InputAction crouch = gameplay.AddAction("Crouch", InputActionType.Button);
            crouch.AddBinding("<Keyboard>/leftCtrl");
            crouch.AddBinding("<Keyboard>/c");

            InputAction jump = gameplay.AddAction("Jump", InputActionType.Button);
            jump.AddBinding("<Keyboard>/space");
            jump.AddBinding("<Gamepad>/buttonSouth");

            InputAction interact = gameplay.AddAction("Interact", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");

            InputAction fire = gameplay.AddAction("Fire", InputActionType.Button);
            fire.AddBinding("<Mouse>/leftButton");
            fire.AddBinding("<Gamepad>/rightTrigger");

            InputAction aim = gameplay.AddAction("Aim", InputActionType.Button);
            aim.AddBinding("<Mouse>/rightButton");
            aim.AddBinding("<Gamepad>/leftTrigger");

            InputAction reload = gameplay.AddAction("Reload", InputActionType.Button);
            reload.AddBinding("<Keyboard>/r");

            InputAction switchWeapon = gameplay.AddAction("SwitchWeapon", InputActionType.Button);
            switchWeapon.AddBinding("<Keyboard>/q");

            InputActionMap ui = asset.AddActionMap("UI");
            InputAction pause = ui.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");

            File.WriteAllText(AssetPath, asset.ToJson());
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);

            InputActionAsset imported = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            if (imported == null)
            {
                Debug.LogError("[Input] Input actions asset could not be imported: " + AssetPath);
                return null;
            }

            Debug.Log("[Input] Generated input actions asset with maps: Gameplay, UI.");
            return imported;
        }
    }
}
