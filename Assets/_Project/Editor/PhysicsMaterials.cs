using System.IO;
using UnityEditor;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Creates the shared PhysicsMaterial assets. They live as real assets so a prefab can point at
    /// them and so the tuning is visible in the Inspector instead of hidden in code.
    /// </summary>
    public static class PhysicsMaterials
    {
        public const string Root = "Assets/_Project/Settings/Physics";

        // Unity 6 gives a PhysicsMaterial the ".physicsMaterial" extension. Writing one as ".mat"
        // puts a physics asset where the importer expects a Material, and the runner's importer
        // then loops forever on the next reimport, which is what stalled the milestone 2 build.
        private const string Extension = ".physicsMaterial";
        private const string LegacyExtension = ".mat";

        public static void CreateAll()
        {
            Directory.CreateDirectory(Root);
            Make("PM_Concrete", 0.72f, 0.68f, 0f);
            Make("PM_Metal", 0.38f, 0.28f, 0.02f);
            Make("PM_Wood", 0.55f, 0.45f, 0f);
            Make("PM_Rubber", 0.9f, 0.85f, 0.08f);
            Make("PM_Ice", 0.06f, 0.04f, 0f);
            AssetDatabase.SaveAssets();
        }

        public static PhysicsMaterial Get(string name)
        {
            PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(AssetPath(name));
            return material != null
                ? material
                : AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(LegacyAssetPath(name));
        }

        private static void Make(string name, float dynamicFriction, float staticFriction, float bounciness)
        {
            string legacy = LegacyAssetPath(name);
            if (File.Exists(legacy))
            {
                AssetDatabase.DeleteAsset(legacy);
                Debug.Log("[Setup] removed legacy physics asset written with a Material extension: " + legacy);
            }

            string path = AssetPath(name);
            PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null)
            {
                material = new PhysicsMaterial(name);
                AssetDatabase.CreateAsset(material, path);
            }

            material.dynamicFriction = dynamicFriction;
            material.staticFriction = staticFriction;
            material.bounciness = bounciness;
            material.frictionCombine = PhysicsMaterialCombine.Average;
            material.bounceCombine = PhysicsMaterialCombine.Maximum;
            EditorUtility.SetDirty(material);
        }

        private static string AssetPath(string name)
        {
            return Root + "/" + name + Extension;
        }

        private static string LegacyAssetPath(string name)
        {
            return Root + "/" + name + LegacyExtension;
        }
    }
}
