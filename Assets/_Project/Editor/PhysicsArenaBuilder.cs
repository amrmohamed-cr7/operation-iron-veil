using System;
using System.IO;
using IronVeil.Phys;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Builds PhysicsTestArena: a small, repeatable scene where each milestone 2 behaviour has its
    /// own station. Every station is separated so a failure is attributable to one behaviour.
    ///
    /// Stations:
    ///   A - grounding: flat ground, 0.2/0.4/0.6 m steps and a 20 degree ramp.
    ///   B - moving platform: a kinematic platform crossing a 6 m gap between two ledges.
    ///   C - pushable props: four crates on concrete with different masses.
    ///   D - reset pad: a trigger that restores every prop to its authored pose.
    /// </summary>
    public static class PhysicsArenaBuilder
    {
        // Reuses the milestone 1 scene file on purpose: writing a second scene asset makes the
        // runner's broken importer re-import it and the build hangs. Same file, arena contents.
        public const string ScenePath = SceneBuilder.ScenePath;
        private const string MaterialRoot = "Assets/_Project/Art/Materials";

        public static void BuildAll()
        {
            // Start from the milestone 1 environment: it already carries the player, camera, touch
            // UI and input wiring, which the physics stations must not duplicate.
            SceneBuilder.BuildAll();
            Scene scene = EditorSceneManager.GetActiveScene();

            GameObject root = GameObject.Find("PhysicsTestArena") ?? new GameObject("PhysicsTestArena");
            Transform stations = new GameObject("Stations").transform;
            stations.SetParent(root.transform, false);

            Material concreteMaterial = Surface("M_Concrete", "Concrete034", new Vector2(3f, 3f), 0.22f);
            Material metalMaterial = Surface("M_MetalPanel", "Metal032", new Vector2(2f, 2f), 0.5f, 0.85f);

            BuildGroundingStation(stations, concreteMaterial);
            BuildMovingPlatformStation(stations, concreteMaterial, metalMaterial);
            BuildPushableStation(stations, metalMaterial);
            BuildResetStation(stations);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath) ?? "Assets");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[Arena] PASS physics test arena built on top of the milestone 1 scene: " + ScenePath);
        }

        private static void BuildGround(Transform parent, Material material)
        {
            Box(parent, "Ground", new Vector3(0f, -0.25f, 0f), new Vector3(60f, 0.5f, 60f), material, PhysicsLayers.Environment);
        }

        private static void BuildGroundingStation(Transform parent, Material material)
        {
            Transform station = Group(parent, "StationA_Grounding", new Vector3(-12f, 0f, 6f));

            float[] heights = { 0.2f, 0.4f, 0.6f };
            for (int i = 0; i < heights.Length; i++)
            {
                float height = heights[i];
                Box(station, "Step_" + (i + 1) + "_" + Mathf.RoundToInt(height * 100f) + "cm",
                    new Vector3(0f, height * 0.5f, i * 1.2f),
                    new Vector3(4f, height, 1f), material, PhysicsLayers.Environment);
            }

            GameObject ramp = Box(station, "Ramp_20deg", new Vector3(3.5f, 0.62f, 2f),
                new Vector3(3f, 0.3f, 6f), material, PhysicsLayers.Environment);
            ramp.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
        }

        private static void BuildMovingPlatformStation(Transform parent, Material ledgeMaterial, Material platformMaterial)
        {
            Transform station = Group(parent, "StationB_MovingPlatform", new Vector3(0f, 0f, 14f));

            // Ledges are 0.6 m tall so the player can jump on from the parade ground (jump height
            // is 1.15 m). Their tops and the platform top share one height, so stepping on and off
            // is a flat walk and not a 0.2 m lip that used to trip the controller.
            Box(station, "Ledge_Start", new Vector3(-4.5f, 0.3f, 0f), new Vector3(5f, 0.6f, 6f), ledgeMaterial, PhysicsLayers.Environment);
            Box(station, "Ledge_End", new Vector3(4.5f, 0.3f, 0f), new Vector3(5f, 0.6f, 6f), ledgeMaterial, PhysicsLayers.Environment);

            // Docked at the start ledge (spans -3..0 over the ledge edge at -2) and travelling 4 m
            // to dock on the end ledge (spans 1..4 over its edge at 2). The 6 m offset used to send
            // the platform 2 m inside the far ledge and left a 0.5 m gap at both ends.
            GameObject platform = Box(station, "MovingPlatform", new Vector3(-1.5f, 0.5f, 0f),
                new Vector3(3f, 0.2f, 3f), platformMaterial, PhysicsLayers.MovingPlatform);
            Rigidbody body = platform.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            MovingPlatform mover = platform.AddComponent<MovingPlatform>();
            SerializedObject moverObject = new SerializedObject(mover);
            moverObject.FindProperty("offset").vector3Value = new Vector3(4f, 0f, 0f);
            moverObject.FindProperty("cycleSeconds").floatValue = 6f;
            moverObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPushableStation(Transform parent, Material material)
        {
            Transform station = Group(parent, "StationC_Pushable", new Vector3(12f, 0f, 4f));

            for (int i = 0; i < 4; i++)
            {
                GameObject crate = Box(station, "PushableCrate_" + (i + 1),
                    new Vector3(i * 1.4f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), material, PhysicsLayers.Interactive);
                Rigidbody body = crate.AddComponent<Rigidbody>();
                body.mass = 8f + i * 4f;
                body.drag = 0.4f;
                body.angularDrag = 0.6f;
                PushableProp prop = crate.AddComponent<PushableProp>();
                SerializedObject propObject = new SerializedObject(prop);
                propObject.FindProperty("mass").floatValue = 8f + i * 4f;
                propObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildResetStation(Transform parent)
        {
            Transform station = Group(parent, "StationD_ResetPad", new Vector3(12f, 0f, -4f));
            GameObject pad = Box(station, "ResetPad", new Vector3(0f, 0.05f, 0f),
                new Vector3(3f, 0.1f, 3f), null, PhysicsLayers.TriggerZone);
            Collider collider = pad.GetComponent<Collider>();
            if (collider != null)
            {
                collider.isTrigger = true;
            }

            pad.AddComponent<ResetStation>();
        }

        private static void BuildLighting(Transform parent)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.20f, 0.22f, 0.26f);

            GameObject sun = new GameObject("Sun");
            sun.transform.SetParent(parent, false);
            sun.transform.rotation = Quaternion.Euler(52f, -34f, 0f);
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.6f;
            light.shadows = LightShadows.Soft;
        }

        private static void BuildPlayer(Transform parent)
        {
            GameObject player = new GameObject("Player");
            player.transform.SetParent(parent, false);
            player.transform.position = new Vector3(0f, 1.1f, -6f);
            player.layer = PhysicsLayers.Player;
            player.tag = "Player";

            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.32f;
            controller.center = new Vector3(0f, 0.9f, 0f);

            player.AddComponent<IronVeil.Player.PlayerMotor>();

            GameObject cameraObject = new GameObject("PlayerCamera");
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 68f;
            cameraObject.AddComponent<AudioListener>();
        }

        private static Material Surface(string name, string textureSet, Vector2 tiling, float smoothness, float metallic = 0f)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
            if (material != null)
            {
                return material;
            }

            return MaterialLibrary.AmbientCg(textureSet, name, smoothness, metallic, tiling);
        }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);
            group.transform.position = position;
            return group.transform;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, int layer)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.layer = layer;

            Renderer renderer = box.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }
                else
                {
                    renderer.enabled = false;
                }
            }

            return box;
        }
    }
}
