using System.Collections.Generic;
using System.IO;
using IronVeil.Core;
using IronVeil.Input;
using IronVeil.Player;
using IronVeil.UI;
// URP 17 also defines UnityEngine.Rendering.DebugOverlay, so the project's overlay type is aliased.
using DebugOverlay = IronVeil.UI.DebugOverlay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Builds the player test scene, the player prefab and the HUD from code so the whole
    /// foundation is reproducible in CI. The result is a normal Unity scene and prefab: open it
    /// in the editor and every object, component and serialized reference is inspectable.
    /// </summary>
    public static class SceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/PF_TestEnvironment.unity";

        /// <summary>
        /// Off for the preview: writing the scene makes the runner's broken importer re-import it,
        /// which hangs the editor. The preview renders the scene while it is still in memory.
        /// </summary>
        public static bool SaveSceneToDisk = true;
        public const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        public const string HdriPath = "Assets/_Project/Art/Sky/kloofendal_48d_partly_cloudy_puresky_2k.hdr";

        private static Material _matGround;
        private static Material _matAsphalt;
        private static Material _matWall;
        private static Material _matMetal;
        private static Material _matConcrete;
        private static readonly Dictionary<string, Dictionary<string, Material>> _propMaterials =
            new Dictionary<string, Dictionary<string, Material>>();

        public static void BuildAll()
        {
            // No AssetDatabase.Refresh() here: the build entry point already waits for the import
            // queue to finish, and refreshing from inside it re-enters the queue.
            EnsureFolders();

            InputActionAsset inputAsset = InputActionsBuilder.EnsureInputAsset();
            BuildMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Transform systems = NewGroup("Systems", null);
            Transform environment = NewGroup("Environment", null);
            Transform geometry = NewGroup("Geometry", environment);
            Transform props = NewGroup("Props", environment);
            Transform lighting = NewGroup("Lighting", null);

            ConfigureLighting(lighting);
            BuildGeometry(geometry);
            BuildProps(props);

            GameObject playerRoot = BuildPlayerObject(inputAsset);
            SpawnPoint spawn = BuildSpawn(systems);

            GameObject player = null;
            GameObject playerPrefab = PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
            if (playerPrefab != null)
            {
                player = PrefabUtility.InstantiatePrefab(playerPrefab, scene) as GameObject;
            }

            if (player == null)
            {
                // A prefab that cannot be persisted must not stop the scene: keep the object we built.
                Debug.LogWarning("[Scene] Player prefab could not be instantiated; using the in-scene object.");
                player = playerRoot;
            }
            else
            {
                Object.DestroyImmediate(playerRoot);
            }

            player.name = "Player";
            player.transform.position = spawn.Position;
            player.transform.rotation = Quaternion.Euler(0f, spawn.Yaw, 0f);

            BuildFallReset(systems, spawn, player.GetComponent<PlayerMotor>());
            BuildManagers(systems, player.GetComponent<PlayerInputReader>());
            BuildHud(systems, player);

            EditorSceneManager.MarkSceneDirty(scene);
            if (SaveSceneToDisk)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else
            {
                Debug.Log("[Scene] preview mode: scene kept in memory, not saved");
            }
            AddSceneToBuildSettings();

            Debug.Log("[Scene] PASS scene built and saved: " + ScenePath);
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/_Project/Scenes",
                "Assets/_Project/Prefabs",
                "Assets/_Project/Settings",
                "Assets/_Project/Art/Materials"
            };

            foreach (string folder in folders)
            {
                EnsureFolder(folder);
            }
        }

        private static Transform NewGroup(string name, Transform parent)
        {
            GameObject group = new GameObject(name);
            if (parent != null)
            {
                group.transform.SetParent(parent, false);
            }

            return group.transform;
        }

        private static void EnsureFolder(string folder)
        {
            string[] parts = folder.Split('/');
            string current = parts[0];

            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static void BuildMaterials()
        {
            _matGround = MaterialLibrary.AmbientCg("Ground054", "M_GroundGravel", 0.12f, 0f, new Vector2(14f, 14f));
            _matAsphalt = MaterialLibrary.AmbientCg("Asphalt012", "M_Asphalt", 0.28f, 0f, new Vector2(10f, 10f));
            _matWall = MaterialLibrary.AmbientCg("Concrete048", "M_WallConcrete", 0.18f, 0f, new Vector2(6f, 2.5f));
            _matConcrete = MaterialLibrary.AmbientCg("Concrete034", "M_Concrete", 0.22f, 0f, new Vector2(3f, 3f));
            _matMetal = MaterialLibrary.AmbientCg("Metal032", "M_MetalPanel", 0.52f, 0.9f, new Vector2(3f, 3f));
        }

        private static void ConfigureLighting(Transform root)
        {
            Material sky = MaterialLibrary.Skybox(HdriPath);
            if (sky != null)
            {
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 0.35f;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.20f, 0.22f, 0.26f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 120f;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.7f);

            GameObject sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(root, false);
            sunObject.transform.rotation = Quaternion.Euler(52f, -34f, 0f);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 0.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;

            GameObject fillObject = new GameObject("FillLight_Corridor");
            fillObject.transform.SetParent(root, false);
            fillObject.transform.position = new Vector3(0f, 2.2f, 12f);
            Light fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = new Color(0.75f, 0.85f, 1f);
            fill.intensity = 1.2f;
            fill.range = 14f;
            fill.shadows = LightShadows.None;

            GameObject platformLightObject = new GameObject("FillLight_Platform");
            platformLightObject.transform.SetParent(root, false);
            platformLightObject.transform.position = new Vector3(14f, 5f, 14f);
            Light platformLight = platformLightObject.AddComponent<Light>();
            platformLight.type = LightType.Point;
            platformLight.color = new Color(1f, 0.92f, 0.78f);
            platformLight.intensity = 3f;
            platformLight.range = 18f;
            platformLight.shadows = LightShadows.None;

            DynamicGI.UpdateEnvironment();
        }

        private static void BuildGeometry(Transform root)
        {
            Transform ground = NewGroup("Ground", root);
            Box(ground, "GroundPlane", new Vector3(0f, -0.25f, 0f), new Vector3(60f, 0.5f, 60f), _matGround, Layers.Environment);
            Box(ground, "ParadeGround", new Vector3(0f, 0.02f, 0f), new Vector3(36f, 0.04f, 36f), _matAsphalt, Layers.Environment);

            Transform walls = NewGroup("Walls", root);
            Box(walls, "Wall_North", new Vector3(0f, 2.5f, 29.7f), new Vector3(60f, 5f, 0.6f), _matWall, Layers.Environment);
            Box(walls, "Wall_South", new Vector3(0f, 2.5f, -29.7f), new Vector3(60f, 5f, 0.6f), _matWall, Layers.Environment);
            Box(walls, "Wall_East", new Vector3(29.7f, 2.5f, 0f), new Vector3(0.6f, 5f, 60f), _matWall, Layers.Environment);
            Box(walls, "Wall_West", new Vector3(-29.7f, 2.5f, 0f), new Vector3(0.6f, 5f, 60f), _matWall, Layers.Environment);

            Transform ramps = NewGroup("Ramps", root);
            BuildRamp(ramps, "Ramp_15deg", -18f, -16f, 7f, 3f, 15f);
            BuildRamp(ramps, "Ramp_30deg", -14f, -16f, 7f, 3f, 30f);
            BuildRamp(ramps, "Ramp_44deg", -10f, -16f, 7f, 3f, 44f);

            Transform steps = NewGroup("Steps", root);
            Box(steps, "Step_015", new Vector3(4f, 0.075f, -15f), new Vector3(4f, 0.15f, 1f), _matConcrete, Layers.Environment);
            Box(steps, "Step_030", new Vector3(4f, 0.15f, -14f), new Vector3(4f, 0.3f, 1f), _matConcrete, Layers.Environment);
            Box(steps, "Step_045", new Vector3(4f, 0.225f, -13f), new Vector3(4f, 0.45f, 1f), _matConcrete, Layers.Environment);
            Box(steps, "Blocker_105", new Vector3(4f, 0.525f, -12f), new Vector3(4f, 1.05f, 1f), _matMetal, Layers.Environment);

            Transform doorway = NewGroup("DoorwayTest", root);
            Box(doorway, "Doorway_PillarLeft", new Vector3(13f, 1.3f, -12f), new Vector3(0.4f, 2.6f, 0.6f), _matWall, Layers.Environment);
            Box(doorway, "Doorway_PillarRight", new Vector3(15f, 1.3f, -12f), new Vector3(0.4f, 2.6f, 0.6f), _matWall, Layers.Environment);
            Box(doorway, "Doorway_Lintel", new Vector3(14f, 2.8f, -12f), new Vector3(2.4f, 0.4f, 0.6f), _matWall, Layers.Environment);

            Transform ceilingTest = NewGroup("CeilingTests", root);
            Box(ceilingTest, "CrouchCorridor_WallLeft", new Vector3(-2.4f, 0.675f, 12f), new Vector3(0.4f, 1.35f, 8f), _matWall, Layers.Environment);
            Box(ceilingTest, "CrouchCorridor_WallRight", new Vector3(2.4f, 0.675f, 12f), new Vector3(0.4f, 1.35f, 8f), _matWall, Layers.Environment);
            Box(ceilingTest, "CrouchCorridor_Ceiling", new Vector3(0f, 1.5f, 12f), new Vector3(5.2f, 0.3f, 8f), _matConcrete, Layers.Environment);

            Transform platform = NewGroup("Platforms", root);
            Box(platform, "RaisedPlatform", new Vector3(14f, 1.25f, 16f), new Vector3(7f, 2.5f, 7f), _matConcrete, Layers.Environment);
            BuildRamp(platform, "PlatformRamp_30deg", 14f, 8f, 5f, 3f, 30f);
        }

        private static void BuildRamp(Transform parent, string name, float x, float zStart, float length, float width, float angleDegrees)
        {
            float angle = angleDegrees * Mathf.Deg2Rad;
            float thickness = 0.4f;
            float centerY = (length * 0.5f) * Mathf.Sin(angle) + (thickness * 0.5f) * Mathf.Cos(angle);
            float centerZ = zStart + (length * 0.5f) * Mathf.Cos(angle);

            GameObject ramp = Box(parent, name, new Vector3(x, centerY, centerZ),
                new Vector3(width, thickness, length), _matAsphalt, Layers.Environment);
            ramp.transform.localRotation = Quaternion.Euler(-angleDegrees, 0f, 0f);
        }

        private static void BuildProps(Transform root)
        {
            Place(root, "old_military_crate", new Vector3(-8f, 0f, -6f), 12f, 1f, 0.25f, 0.1f);
            Place(root, "old_military_crate", new Vector3(-7.3f, 0.62f, -6.5f), 40f, 0.9f, 0.25f, 0.1f);
            Place(root, "wooden_crate_02", new Vector3(-6f, 0f, -4f), 0f, 1f, 0.2f, 0.05f);
            Place(root, "barrel_03", new Vector3(2f, 0f, -6f), 0f, 1f, 0.45f, 0.8f);
            Place(root, "barrel_03", new Vector3(2.9f, 0f, -5.2f), 60f, 1f, 0.45f, 0.8f);
            Place(root, "concrete_road_barrier", new Vector3(6f, 0f, 2f), 0f, 1f, 0.2f, 0f);
            Place(root, "concrete_road_barrier", new Vector3(6f, 0f, 7f), 0f, 1f, 0.2f, 0f);
            Place(root, "metal_trash_can", new Vector3(10f, 0f, -4f), 0f, 1f, 0.35f, 0.6f);
            Place(root, "old_tyre", new Vector3(11f, 0f, -2f), 0f, 1f, 0.15f, 0f);
            Place(root, "old_tyre", new Vector3(11.6f, 0.26f, -1.7f), 30f, 1f, 0.15f, 0f);
            Place(root, "water_manhole_cover", new Vector3(0f, 0.04f, -2f), 0f, 1f, 0.3f, 0.6f);
            Place(root, "street_lamp_01", new Vector3(-6f, 0f, 4f), 90f, 1f, 0.35f, 0.5f);
            Place(root, "street_lamp_01", new Vector3(8f, 0f, 10f), 90f, 1f, 0.35f, 0.5f);
            Place(root, "modular_chainlink_fence", new Vector3(-16f, 0f, 8f), 0f, 1f, 0.3f, 0.4f);
            Place(root, "modular_chainlink_fence", new Vector3(-16f, 0f, 12f), 0f, 1f, 0.3f, 0.4f);
            Place(root, "modular_industrial_pipes_01", new Vector3(-19f, 0f, -2f), 0f, 1f, 0.4f, 0.7f);
            Place(root, "flood_lights", new Vector3(16f, 0f, -18f), 200f, 1f, 0.4f, 0.6f);
            Place(root, "security_light", new Vector3(18f, 2.4f, -6f), 180f, 1f, 0.3f, 0.4f);
            Place(root, "metal_trash_can", new Vector3(-12f, 0f, 20f), 0f, 1f, 0.35f, 0.6f);
            Place(root, "wooden_crate_02", new Vector3(14f, 2.5f, 14f), 0f, 1f, 0.2f, 0.05f);
        }

        /// <summary>Every prop id, longest first, so a name like old_military_crate_-8_-6 resolves.</summary>
        public static readonly string[] PropModels =
        {
            "modular_industrial_pipes_01",
            "modular_chainlink_fence",
            "concrete_road_barrier",
            "water_manhole_cover",
            "old_military_crate",
            "street_lamp_01",
            "metal_trash_can",
            "wooden_crate_02",
            "security_light",
            "flood_lights",
            "barrel_03",
            "old_tyre"
        };

        /// <summary>Maps a placed prop's object name back to the model id it was built from.</summary>
        public static string ModelIdFor(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return null;
            }

            foreach (string modelId in PropModels)
            {
                if (objectName.StartsWith(modelId + "_", System.StringComparison.Ordinal))
                {
                    return modelId;
                }
            }

            return null;
        }

        private struct PropShape
        {
            public PrimitiveType Type;
            public Vector3 Size;
            public float GroundOffset;
        }

        private static PropShape ShapeFor(string modelId)
        {
            switch (modelId)
            {
                case "old_military_crate":
                    return Cube(0.75f, 0.6f, 0.75f);
                case "wooden_crate_02":
                    return Cube(0.85f, 0.85f, 0.85f);
                case "concrete_road_barrier":
                    return Cube(2.0f, 1.0f, 0.6f);
                case "modular_chainlink_fence":
                    return Cube(3.0f, 2.0f, 0.06f);
                case "flood_lights":
                    return Cube(0.9f, 0.5f, 0.45f);
                case "security_light":
                    return Cube(0.45f, 0.22f, 0.22f);
                case "barrel_03":
                    return Cylinder(0.6f, 0.9f);
                case "metal_trash_can":
                    return Cylinder(0.55f, 0.9f);
                case "old_tyre":
                    return Cylinder(0.66f, 0.24f);
                case "water_manhole_cover":
                    return Cylinder(0.78f, 0.08f);
                case "street_lamp_01":
                    return Cylinder(0.22f, 4.6f);
                case "modular_industrial_pipes_01":
                    return Cylinder(0.5f, 3.0f);
                default:
                    return Cube(0.8f, 0.8f, 0.8f);
            }
        }

        private static PropShape Cube(float width, float height, float depth)
        {
            return new PropShape
            {
                Type = PrimitiveType.Cube,
                Size = new Vector3(width, height, depth),
                GroundOffset = height * 0.5f
            };
        }

        private static PropShape Cylinder(float diameter, float height)
        {
            // Unity's cylinder is 2 units tall and 1 wide before scaling.
            return new PropShape
            {
                Type = PrimitiveType.Cylinder,
                Size = new Vector3(diameter, height * 0.5f, diameter),
                GroundOffset = height * 0.5f
            };
        }

        private static void BuildPrimitiveProp(Transform root, string modelId, Vector3 position, float yaw,
            float scale, float smoothness, float metallic)
        {
            PropShape shape = ShapeFor(modelId);
            GameObject instance = GameObject.CreatePrimitive(shape.Type);
            instance.name = modelId + "_" + Mathf.RoundToInt(position.x) + "_" + Mathf.RoundToInt(position.z);
            instance.transform.SetParent(root, false);
            instance.transform.position = position + Vector3.up * (shape.GroundOffset * scale);
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = shape.Size * scale;
            SetLayerRecursive(instance, Layers.Environment);

            Renderer renderer = instance.GetComponent<Renderer>();
            Material material = MaterialLibrary.ModelFallbackMaterial(modelId, smoothness, metallic);
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            Debug.Log("[Scene] prop " + modelId + " built from " + shape.Type + " at " + position);
        }

        private static void Place(Transform root, string modelId, Vector3 position, float yaw, float scale,
            float smoothness, float metallic)
        {
            string path = MaterialLibrary.ModelRoot + "/" + modelId + "/" + modelId + "_2k.fbx";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                // The FBX importer is unusable on this runner, so the prop is built from a
                // primitive with the model's own diffuse map instead of being dropped.
                BuildPrimitiveProp(root, modelId, position, yaw, scale, smoothness, metallic);
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.name = modelId + "_" + Mathf.RoundToInt(position.x) + "_" + Mathf.RoundToInt(position.z);
            instance.transform.SetParent(root, false);
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = Vector3.one * scale;
            SetLayerRecursive(instance, Layers.Environment);

            if (!_propMaterials.TryGetValue(modelId, out Dictionary<string, Material> materials))
            {
                materials = MaterialLibrary.ModelMaterials(modelId, smoothness, metallic);
                _propMaterials[modelId] = materials;
            }

            Material fallback = null;
            foreach (Material material in materials.Values)
            {
                fallback = material;
                break;
            }

            if (fallback == null)
            {
                fallback = MaterialLibrary.AmbientCg("Metal032", "M_PropFallback", 0.4f, 0.6f, Vector2.one);
            }

            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] assigned = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < assigned.Length; i++)
                {
                    string sourceName = renderer.sharedMaterials[i] != null
                        ? renderer.sharedMaterials[i].name.ToLowerInvariant()
                        : string.Empty;

                    assigned[i] = ResolvePropMaterial(materials, sourceName, fallback);
                }

                renderer.sharedMaterials = assigned;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }

            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.GetComponent<Collider>() == null)
                {
                    filter.gameObject.AddComponent<MeshCollider>();
                }
            }

            GameObjectUtility.SetStaticEditorFlags(instance, StaticEditorFlags.BatchingStatic);
        }

        private static Material ResolvePropMaterial(Dictionary<string, Material> materials, string sourceName, Material fallback)
        {
            if (materials.Count == 0)
            {
                return fallback;
            }

            foreach (KeyValuePair<string, Material> pair in materials)
            {
                if (!string.IsNullOrEmpty(sourceName) && sourceName.Contains(pair.Key))
                {
                    return pair.Value;
                }
            }

            return fallback;
        }

        private static GameObject BuildPlayerObject(InputActionAsset inputAsset)
        {
            GameObject root = new GameObject("Player");
            root.layer = Layers.Player;
            root.transform.position = Vector3.zero;

            CharacterController controller = root.AddComponent<CharacterController>();
            controller.radius = 0.35f;
            controller.height = 1.8f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.slopeLimit = 46f;
            controller.stepOffset = 0.35f;
            controller.skinWidth = 0.02f;
            controller.minMoveDistance = 0.001f;

            PlayerInputReader reader = root.AddComponent<PlayerInputReader>();
            PlayerMotor motor = root.AddComponent<PlayerMotor>();
            PlayerLook look = root.AddComponent<PlayerLook>();
            PlayerCameraRig rig = root.AddComponent<PlayerCameraRig>();
            AudioSource audioSource = root.AddComponent<AudioSource>();
            FootstepPlayer footsteps = root.AddComponent<FootstepPlayer>();

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;

            GameObject pivotObject = new GameObject("CameraPivot");
            pivotObject.transform.SetParent(root.transform, false);
            pivotObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            Transform pivot = pivotObject.transform;

            GameObject cameraObject = new GameObject("MainCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(pivot, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 250f;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            cameraObject.AddComponent<AudioListener>();

            SetField(reader, "actionsAsset", inputAsset);
            SetField(motor, "input", reader);
            SetLayerMask(motor, "groundMask", Layers.GroundMask);
            SetLayerMask(motor, "blockingMask", Layers.BlockingMask);
            SetField(look, "input", reader);
            SetField(look, "yawRoot", root.transform);
            SetField(look, "pitchRoot", pivot);
            SetField(rig, "motor", motor);
            SetField(rig, "pivot", pivot);
            SetField(footsteps, "motor", motor);
            SetField(footsteps, "source", audioSource);
            SetArray(footsteps, "clips", LoadFootstepClips());

            return root;
        }

        private static Object[] LoadFootstepClips()
        {
            List<Object> clips = new List<Object>();
            string folder = "Assets/_Project/Art/Audio/Footsteps";
            if (!Directory.Exists(folder))
            {
                Debug.LogWarning("[Scene] Footstep folder is missing; footsteps will be silent.");
                return clips.ToArray();
            }

            string[] files = Directory.GetFiles(folder, "*.ogg");
            System.Array.Sort(files);
            foreach (string file in files)
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(file.Replace('\\', '/'));
                if (clip != null)
                {
                    clips.Add(clip);
                }
            }

            Debug.Log("[Scene] Footstep clips loaded: " + clips.Count);
            return clips.ToArray();
        }

        private static SpawnPoint BuildSpawn(Transform parent)
        {
            GameObject spawnObject = new GameObject("PlayerSpawn");
            spawnObject.transform.SetParent(parent, false);
            spawnObject.transform.position = new Vector3(0f, 0.1f, -22f);
            spawnObject.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            return spawnObject.AddComponent<SpawnPoint>();
        }

        private static void BuildFallReset(Transform parent, SpawnPoint spawn, PlayerMotor motor)
        {
            GameObject zone = new GameObject("FallResetZone");
            zone.transform.SetParent(parent, false);
            zone.transform.position = new Vector3(0f, -6f, 0f);
            BoxCollider collider = zone.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(120f, 2f, 120f);
            zone.layer = Layers.TriggerZone;

            FallResetZone reset = zone.AddComponent<FallResetZone>();
            SetField(reset, "player", motor);
            SetField(reset, "spawn", spawn.transform);
        }

        private static void BuildManagers(Transform parent, PlayerInputReader reader)
        {
            GameObject managers = new GameObject("GameManager");
            managers.transform.SetParent(parent, false);

            GameManager gameManager = managers.AddComponent<GameManager>();
            SetField(gameManager, "input", reader);

            managers.AddComponent<FrameRateController>();
            managers.AddComponent<SceneSelfCheck>();
        }

        private static void BuildHud(Transform parent, GameObject player)
        {
            GameObject canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject safeArea = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
            safeArea.transform.SetParent(canvasObject.transform, false);
            Stretch((RectTransform)safeArea.transform);

            GameObject controls = new GameObject("Controls", typeof(RectTransform), typeof(CanvasGroup), typeof(HudController));
            controls.transform.SetParent(safeArea.transform, false);
            Stretch((RectTransform)controls.transform);

            Transform controlsTransform = controls.transform;

            // The look region is created first so every action button sits above it for raycasts.
            GameObject lookArea = new GameObject("LookArea", typeof(RectTransform), typeof(Image), typeof(TouchLookArea));
            lookArea.transform.SetParent(controlsTransform, false);
            RectTransform lookRect = (RectTransform)lookArea.transform;
            lookRect.anchorMin = new Vector2(0.32f, 0f);
            lookRect.anchorMax = new Vector2(1f, 1f);
            lookRect.offsetMin = Vector2.zero;
            lookRect.offsetMax = Vector2.zero;
            Image lookImage = lookArea.GetComponent<Image>();
            lookImage.color = new Color(0f, 0f, 0f, 0f);
            lookImage.raycastTarget = true;

            PlayerInputReader reader = player.GetComponent<PlayerInputReader>();
            GameManager gameManager = Object.FindObjectOfType<GameManager>();

            SetField(lookArea.GetComponent<TouchLookArea>(), "input", reader);

            GameObject joystick = new GameObject("Joystick", typeof(RectTransform), typeof(Image), typeof(VirtualJoystick));
            joystick.transform.SetParent(controlsTransform, false);
            RectTransform joystickRect = (RectTransform)joystick.transform;
            joystickRect.anchorMin = new Vector2(0f, 0f);
            joystickRect.anchorMax = new Vector2(0f, 0f);
            joystickRect.pivot = new Vector2(0.5f, 0.5f);
            joystickRect.anchoredPosition = new Vector2(280f, 260f);
            joystickRect.sizeDelta = new Vector2(320f, 320f);
            Image joystickImage = joystick.GetComponent<Image>();
            joystickImage.color = new Color(1f, 1f, 1f, 0.22f);

            GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(joystick.transform, false);
            RectTransform handleRect = (RectTransform)handle.transform;
            handleRect.sizeDelta = new Vector2(140f, 140f);
            Image handleImage = handle.GetComponent<Image>();
            handleImage.color = new Color(0.85f, 0.9f, 0.85f, 0.6f);

            VirtualJoystick joystickComponent = joystick.GetComponent<VirtualJoystick>();
            SetField(joystickComponent, "background", joystickRect);
            SetField(joystickComponent, "handle", handleRect);
            SetField(joystickComponent, "input", reader);
            SetField(joystickComponent, "backgroundImage", joystickImage);
            SetField(joystickComponent, "handleImage", handleImage);
            SetFloat(joystickComponent, "radius", 150f);

            CreateButton(controlsTransform, "Button_Jump", "JUMP", TouchButtonAction.Jump, new Vector2(-200f, 200f),
                new Vector2(170f, 170f), reader, gameManager);
            CreateButton(controlsTransform, "Button_Sprint", "SPRINT", TouchButtonAction.SprintHold, new Vector2(-200f, 400f),
                new Vector2(150f, 150f), reader, gameManager);
            CreateButton(controlsTransform, "Button_Crouch", "CROUCH", TouchButtonAction.CrouchHold, new Vector2(-390f, 200f),
                new Vector2(150f, 150f), reader, gameManager);
            CreateButton(controlsTransform, "Button_Pause", "II", TouchButtonAction.Pause, new Vector2(-90f, -90f),
                new Vector2(110f, 110f), reader, gameManager, true);

            GameObject crosshair = new GameObject("Crosshair", typeof(RectTransform), typeof(Image));
            crosshair.transform.SetParent(controlsTransform, false);
            RectTransform crosshairRect = (RectTransform)crosshair.transform;
            crosshairRect.anchorMin = new Vector2(0.5f, 0.5f);
            crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
            crosshairRect.sizeDelta = new Vector2(8f, 8f);
            crosshair.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.75f);
            crosshair.GetComponent<Image>().raycastTarget = false;

            GameObject debugText = new GameObject("DebugOverlay", typeof(RectTransform), typeof(Text), typeof(DebugOverlay));
            debugText.transform.SetParent(controlsTransform, false);
            RectTransform debugRect = (RectTransform)debugText.transform;
            debugRect.anchorMin = new Vector2(0f, 1f);
            debugRect.anchorMax = new Vector2(0f, 1f);
            debugRect.pivot = new Vector2(0f, 1f);
            debugRect.anchoredPosition = new Vector2(24f, -24f);
            debugRect.sizeDelta = new Vector2(520f, 220f);
            Text debugLabel = debugText.GetComponent<Text>();
            debugLabel.font = BuiltinFont();
            debugLabel.fontSize = 22;
            debugLabel.color = new Color(0.75f, 1f, 0.8f, 0.9f);
            debugLabel.alignment = TextAnchor.UpperLeft;
            debugLabel.raycastTarget = false;
            SetField(debugText.GetComponent<DebugOverlay>(), "label", debugLabel);
            SetField(debugText.GetComponent<DebugOverlay>(), "motor", player.GetComponent<PlayerMotor>());
            SetField(debugText.GetComponent<DebugOverlay>(), "input", reader);

            GameObject pausePanel = new GameObject("PauseOverlay", typeof(RectTransform), typeof(Image), typeof(PausePanel));
            pausePanel.transform.SetParent(canvasObject.transform, false);
            Stretch((RectTransform)pausePanel.transform);
            pausePanel.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.04f, 0.72f);

            GameObject pauseLabelObject = new GameObject("PauseLabel", typeof(RectTransform), typeof(Text));
            pauseLabelObject.transform.SetParent(pausePanel.transform, false);
            RectTransform pauseLabelRect = (RectTransform)pauseLabelObject.transform;
            pauseLabelRect.anchorMin = new Vector2(0.5f, 0.5f);
            pauseLabelRect.anchorMax = new Vector2(0.5f, 0.5f);
            pauseLabelRect.sizeDelta = new Vector2(900f, 200f);
            Text pauseLabel = pauseLabelObject.GetComponent<Text>();
            pauseLabel.font = BuiltinFont();
            pauseLabel.fontSize = 64;
            pauseLabel.alignment = TextAnchor.MiddleCenter;
            pauseLabel.color = new Color(0.92f, 0.95f, 0.92f, 1f);
            pauseLabel.text = "PAUSED";
            pauseLabel.raycastTarget = false;

            PausePanel pauseComponent = pausePanel.GetComponent<PausePanel>();
            SetField(pauseComponent, "panelRoot", pausePanel);
            SetField(pauseComponent, "messageLabel", pauseLabel);
            SetField(pauseComponent, "gameManager", gameManager);

            HudController hud = controls.GetComponent<HudController>();
            SetField(hud, "scaleRoot", (RectTransform)controls.transform);
            SetField(hud, "controlGroup", controls.GetComponent<CanvasGroup>());

            try
            {
                GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventSystemObject.transform.SetParent(parent, false);
                InputSystemUIInputModule module = eventSystemObject.GetComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }
            catch (System.Exception exception)
            {
                // The Input System throws while resolving UI actions in batchmode; the HUD is still
                // usable through the touch components, so the scene build must not stop here.
                Debug.LogWarning("[Scene] UI input module could not be initialised: " + exception.Message);
            }
        }

        private static void CreateButton(Transform parent, string name, string label, TouchButtonAction action,
            Vector2 anchoredPosition, Vector2 size, PlayerInputReader reader, GameManager gameManager, bool topRight = false)
        {
            GameObject button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TouchButton));
            button.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = topRight ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            rect.anchorMax = topRight ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            Image image = button.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.16f);

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(button.transform, false);
            Stretch((RectTransform)labelObject.transform);
            Text text = labelObject.GetComponent<Text>();
            text.font = BuiltinFont();
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.92f, 0.96f, 0.92f, 0.95f);
            text.text = label;
            text.raycastTarget = false;

            TouchButton component = button.GetComponent<TouchButton>();
            SetField(component, "input", reader);
            SetField(component, "gameManager", gameManager);
            SetField(component, "targetGraphic", image);
            SetInt(component, "action", (int)action);
        }

        private static Font BuiltinFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            return font;
        }

        private static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, int layer)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPosition;
            box.transform.localScale = size;
            box.layer = layer;

            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            GameObjectUtility.SetStaticEditorFlags(box, StaticEditorFlags.BatchingStatic);
            return box;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetLayerRecursive(GameObject target, int layer)
        {
            target.layer = layer;
            foreach (Transform child in target.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }

        private static void AddSceneToBuildSettings()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[Scene] Build settings updated with " + ScenePath);
        }

        private static void SetField(Object target, string fieldName, Object value)
        {
            SerializedProperty property = FindProperty(target, fieldName);
            if (property == null)
            {
                return;
            }

            property.objectReferenceValue = value;
            property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string fieldName, int value)
        {
            SerializedProperty property = FindProperty(target, fieldName);
            if (property == null)
            {
                return;
            }

            property.intValue = value;
            property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string fieldName, float value)
        {
            SerializedProperty property = FindProperty(target, fieldName);
            if (property == null)
            {
                return;
            }

            property.floatValue = value;
            property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetLayerMask(Object target, string fieldName, int mask)
        {
            SerializedProperty property = FindProperty(target, fieldName);
            if (property == null)
            {
                return;
            }

            property.intValue = mask;
            property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string fieldName, Object[] values)
        {
            SerializedProperty property = FindProperty(target, fieldName);
            if (property == null)
            {
                return;
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty FindProperty(Object target, string fieldName)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError("[Scene] Serialized field '" + fieldName + "' was not found on " +
                               target.GetType().Name + ". The object will be left unconfigured.");
            }

            return property;
        }
    }
}
