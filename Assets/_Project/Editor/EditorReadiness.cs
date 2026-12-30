using System;
using UnityEditor;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Runs editor work only once the project's assets are actually readable. Editor flags such as
    /// isUpdating are not a reliable signal in batchmode: the import worker can still be building
    /// artifacts, and working (or exiting) during that leaves the artifact database unusable, so
    /// every later import fails with "Build asset version error". This waits for a real asset.
    /// </summary>
    public static class EditorReadiness
    {
        /// <summary>A downloaded CC0 texture: present in every run, and imported early.</summary>
        public const string ProbeAssetPath =
            "Assets/_Project/Art/Textures/Ground054/Ground054_2K-JPG_Color.jpg";

        public static void WhenAssetReady(Action action, string probePath, double timeoutMinutes, string label)
        {
            DateTime started = DateTime.UtcNow;
            bool done = false;
            bool reported = false;

            void Tick()
            {
                if (done)
                {
                    return;
                }

                bool compiling = EditorApplication.isCompiling;
                bool assetReady = AssetDatabase.LoadAssetAtPath<Texture2D>(probePath) != null;
                bool timedOut = (DateTime.UtcNow - started).TotalMinutes > timeoutMinutes;

                if (!assetReady && !timedOut)
                {
                    if (!reported && (DateTime.UtcNow - started).TotalSeconds > 60)
                    {
                        reported = true;
                        Debug.Log("[" + label + "] waiting for " + probePath + " to be importable");
                    }

                    return;
                }

                if (compiling && !timedOut)
                {
                    return;
                }

                done = true;
                EditorApplication.update -= Tick;

                if (!assetReady)
                {
                    Debug.LogWarning("[" + label + "] " + probePath + " never became readable after " +
                                     timeoutMinutes + " minutes; continuing so the log shows why.");
                }
                else
                {
                    Debug.Log("[" + label + "] assets are readable after " +
                              (int)(DateTime.UtcNow - started).TotalSeconds + "s");
                }

                action();
            }

            EditorApplication.update += Tick;
        }
    }
}
