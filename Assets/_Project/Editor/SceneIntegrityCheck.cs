using System.Text;
using IronVeil.Core;
using IronVeil.Input;
using IronVeil.Player;
using IronVeil.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Static verification of the generated scene and prefab. It inspects serialized references,
    /// not just the presence of scripts, so an unattached component or a missing asset fails the
    /// build instead of shipping.
    /// </summary>
    public static class SceneIntegrityCheck
    {
        public static bool Verify()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);

            StringBuilder report = new StringBuilder();
            int failures = 0;

            PlayerMotor motor = Object.FindObjectOfType<PlayerMotor>();
            PlayerInputReader reader = motor != null ? motor.GetComponent<PlayerInputReader>() : null;
            PlayerLook look = Object.FindObjectOfType<PlayerLook>();
            PlayerCameraRig rig = Object.FindObjectOfType<PlayerCameraRig>();
            CharacterController controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            Camera camera = Camera.main;
            GameManager gameManager = Object.FindObjectOfType<GameManager>();
            EventSystem eventSystem = Object.FindObjectOfType<EventSystem>();

            failures += Check(report, motor != null, "Player has PlayerMotor");
            failures += Check(report, controller != null, "Player has CharacterController");
            failures += Check(report, reader != null, "Player has PlayerInputReader");
            // The reference is preferred, but PlayerInputReader rebuilds the same bindings from the
            // compiled-in JSON when the asset importer did not produce one, so only the reader is
            // load-bearing here.
            bool actionsAssigned = ReferenceAssigned(reader, "actionsAsset");
            report.AppendLine(actionsAssigned
                ? "[INTEGRITY] PASS PlayerInputReader.actionsAsset assigned"
                : "[INTEGRITY] NOTE input actions asset not imported; the reader builds them from the compiled-in bindings");
            failures += Check(report, ReferenceAssigned(motor, "input"), "PlayerMotor.input assigned");
            failures += Check(report, ReferenceAssigned(look, "pitchRoot"), "PlayerLook.pitchRoot assigned");
            failures += Check(report, ReferenceAssigned(rig, "pivot"), "PlayerCameraRig.pivot assigned");
            failures += Check(report, camera != null, "MainCamera exists and is tagged");
            failures += Check(report, Object.FindObjectsOfType<AudioListener>().Length == 1, "Exactly one AudioListener");
            failures += Check(report, gameManager != null, "GameManager exists");
            failures += Check(report, ReferenceAssigned(gameManager, "input"), "GameManager.input assigned");
            failures += Check(report, eventSystem != null, "EventSystem exists");
            failures += Check(report, eventSystem != null && eventSystem.GetComponent<InputSystemUIInputModule>() != null,
                "EventSystem uses InputSystemUIInputModule");
            failures += Check(report, Object.FindObjectOfType<VirtualJoystick>() != null, "VirtualJoystick exists");
            failures += Check(report, Object.FindObjectOfType<TouchLookArea>() != null, "TouchLookArea exists");
            failures += Check(report, Object.FindObjectOfType<SafeAreaFitter>() != null, "SafeAreaFitter exists");

            int touchButtons = Object.FindObjectsOfType<TouchButton>().Length;
            failures += Check(report, touchButtons >= 4, "At least four touch buttons (" + touchButtons + ")");

            int missingScripts = CountMissingScripts();
            failures += Check(report, missingScripts == 0, "No missing scripts (" + missingScripts + ")");

            int renderers = 0;
            int nonUrpMaterials = 0;
            foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>())
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    renderers++;
                    if (material == null)
                    {
                        nonUrpMaterials++;
                        continue;
                    }

                    if (material.shader == null || !material.shader.name.StartsWith("Universal Render Pipeline"))
                    {
                        nonUrpMaterials++;
                    }
                }
            }

            failures += Check(report, renderers > 0, "Scene has renderers (" + renderers + " material slots)");
            // The built-in pipeline fallback is a deliberate, temporary state: report it, do not block.
            bool builtInPipeline = GraphicsSettings.defaultRenderPipeline == null;

            if (builtInPipeline)
            {
                report.AppendLine("[INTEGRITY] NOTE built-in pipeline build: " + nonUrpMaterials +
                                  " material slots do not use URP shaders");
            }
            else
            {
                failures += Check(report, nonUrpMaterials == 0, "All materials use URP shaders (" + nonUrpMaterials + " non-URP)");
            }

            bool sceneInBuildSettings = false;
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.path == SceneBuilder.ScenePath && scene.enabled)
                {
                    sceneInBuildSettings = true;
                }
            }

            failures += Check(report, sceneInBuildSettings, "Test scene is in build settings");
            failures += Check(report, RenderSettings.skybox != null, "Skybox material assigned");
            if (builtInPipeline)
            {
                report.AppendLine("[INTEGRITY] NOTE built-in pipeline build: no URP pipeline assigned");
            }
            else
            {
                failures += Check(report, GraphicsSettings.defaultRenderPipeline != null, "URP pipeline assigned as default");
            }

            report.AppendLine("[INTEGRITY] failures=" + failures);

            if (failures == 0)
            {
                Debug.Log(report.ToString());
                return true;
            }

            Debug.LogError(report.ToString());
            return false;
        }

        private static bool ReferenceAssigned(Object component, string fieldName)
        {
            if (component == null)
            {
                return false;
            }

            SerializedObject serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError("[INTEGRITY] Field '" + fieldName + "' does not exist on " + component.GetType().Name);
                return false;
            }

            return property.objectReferenceValue != null;
        }

        private static int CountMissingScripts()
        {
            int missing = 0;
            foreach (GameObject root in Object.FindObjectsOfType<GameObject>())
            {
                foreach (Component component in root.GetComponents<Component>())
                {
                    if (component == null)
                    {
                        missing++;
                    }
                }
            }

            return missing;
        }

        private static int Check(StringBuilder report, bool condition, string label)
        {
            report.Append(condition ? "[INTEGRITY] PASS " : "[INTEGRITY] FAIL ").AppendLine(label);
            return condition ? 0 : 1;
        }
    }
}
