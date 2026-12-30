using System;
using UnityEditor;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Runs editor work only once the project has actually finished importing. In batchmode a
    /// single delayCall, and EditorApplication.update, both fire while the import queue is still
    /// running: working then makes every asset import fail ("Build asset version error") and the
    /// player build crash with "Calls to AssetDatabase.UnregisterCustomDependencyPrefixFilter are
    /// restricted during importing". This waits for the editor to be idle and stay idle, and for a
    /// known asset to be loadable.
    /// </summary>
    public static class EditorReadiness
    {
        /// <summary>A downloaded CC0 texture: present whenever the art is fetched.</summary>
        public const string ProbeAssetPath =
            "Assets/_Project/Art/Textures/Ground054/Ground054_2K-JPG_Color.jpg";

        /// <summary>Always present, used when the art is skipped for this build.</summary>
        public const string ProbeScriptPath = "Assets/_Project/Scripts/Core/GameManager.cs";

        private const double IdleSecondsRequired = 5.0;

        /// <summary>Set when CI builds without the downloaded art (see ArtPipeline).</summary>
        public static bool SkipArtProbe
        {
            get { return Environment.GetEnvironmentVariable("IRONVEIL_SKIP_ART") == "1"; }
        }

        public static void WhenAssetReady(Action action, string probePath, double timeoutMinutes, string label)
        {
            DateTime started = DateTime.UtcNow;
            DateTime? idleSince = null;
            bool done = false;
            bool reported = false;

            void Tick()
            {
                if (done)
                {
                    return;
                }

                bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating;
                bool timedOut = (DateTime.UtcNow - started).TotalMinutes > timeoutMinutes;

                if (busy)
                {
                    idleSince = null;
                }
                else if (idleSince == null)
                {
                    idleSince = DateTime.UtcNow;
                }

                bool idleLongEnough = idleSince.HasValue &&
                                      (DateTime.UtcNow - idleSince.Value).TotalSeconds >= IdleSecondsRequired;

                bool assetReady = SkipArtProbe
                    ? AssetDatabase.LoadAssetAtPath<MonoScript>(ProbeScriptPath) != null
                    : AssetDatabase.LoadAssetAtPath<Texture2D>(probePath) != null;

                if ((!idleLongEnough || !assetReady) && !timedOut)
                {
                    if (!reported && (DateTime.UtcNow - started).TotalSeconds > 30)
                    {
                        reported = true;
                        Debug.Log("[" + label + "] waiting for the project import to finish");
                    }

                    return;
                }

                done = true;
                EditorApplication.update -= Tick;

                if (!assetReady && !timedOut)
                {
                    // Force the queue to finish and verify: in batchmode the initial import can
                    // still be running while the editor reports itself idle.
                    for (int attempt = 0; attempt < 10 && !assetReady; attempt++)
                    {
                        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                        assetReady = SkipArtProbe
                            ? AssetDatabase.LoadAssetAtPath<MonoScript>(ProbeScriptPath) != null
                            : AssetDatabase.LoadAssetAtPath<Texture2D>(probePath) != null;
                        if (!assetReady)
                        {
                            System.Threading.Thread.Sleep(3000);
                        }
                    }
                }

                if (!assetReady)
                {
                    Debug.LogWarning("[" + label + "] probe asset never became readable after " +
                                     timeoutMinutes + " minutes; continuing so the log shows why.");
                }
                else
                {
                    Debug.Log("[" + label + "] project import finished after " +
                              (int)(DateTime.UtcNow - started).TotalSeconds + "s");
                }

                action();
            }

            EditorApplication.update += Tick;
        }
    }
}
