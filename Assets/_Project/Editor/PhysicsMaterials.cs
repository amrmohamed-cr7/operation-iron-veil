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
            return AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(Root + "/" + name + ".mat");
        }

        private static void Make(string name, float dynamicFriction, float staticFriction, float bounciness)
        {
            string path = Root + "/" + name + ".mat";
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
    }
}
