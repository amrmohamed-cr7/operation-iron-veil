using System;
using UnityEditor;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Runs editor work only once the project has finished importing. In batchmode both a single
    /// delayCall and EditorApplication.update fire while the import queue is still running, and
    /// working then breaks everything: asset imports fail with "Build asset version error", the
    /// editor throws "Calls to AssetDatabase.UnregisterCustomDependencyPrefixFilter are restricted
    /// during importing", and BuildPlayer dies with "Must set an output directory through
    /// SetCompileScriptsOutputDirectory". So: wait for idle, force the queue to drain, verify a
    /// known asset loads, and only then act.
    /// </summary>
    public static class EditorReadiness
    {
        /// <summary>A downloaded CC0 texture: present whenever the art is fetched.</summary>
        public const string ProbeAssetPath =
            "Assets/_Project/Art/Textures/Ground054/Ground054_2K-JPG_Color.jpg";

        /// <summary>Always present, used when the art is skipped for this build.</summary>
        public const string ProbeScriptPath = "Assets/_Project/Scripts/Core/GameManager.cs";

        private const double IdleSecondsRequired = 5.0;

        /// <summary>Set when CI builds without the downloaded art.</summary>
        public static bool SkipArtProbe
        {
            get { return Environment.GetEnvironmentVariable("IRONVEIL_SKIP_ART") == "1"; }
        }

        public static void WhenAssetReady(Action action, string probePath, double timeoutMinutes, string label,
            bool probeIsArt = true)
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

                if (!idleLongEnough && !timedOut)
                {
                    return;
                }

                if (!reported)
                {
                    reported = true;
                    Debug.Log("[" + label + "] editor idle, forcing the import queue to drain");
                }

                bool assetReady = false;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    assetReady = !probeIsArt || SkipArtProbe
                        ? AssetDatabase.LoadAssetAtPath<MonoScript>(ProbeScriptPath) != null
                        : AssetDatabase.LoadAssetAtPath<Texture2D>(probePath) != null;
                    if (assetReady || timedOut)
                    {
                        break;
                    }

                    System.Threading.Thread.Sleep(5000);
                }

                done = true;
                EditorApplication.update -= Tick;

                if (!assetReady)
                {
                    Debug.LogWarning("[" + label + "] probe asset still not readable after " +
                                     (int)(DateTime.UtcNow - started).TotalSeconds + "s; continuing so the log shows why.");
                }
                else
                {
                    Debug.Log("[" + label + "] project import finished after " +
                              (int)(DateTime.UtcNow - started).TotalSeconds + "s");
                }

                // Hand off to delayCall: work started from inside EditorApplication.update runs
                // in a context where the player build cannot initialise its script compilation
                // ("Must set an output directory through SetCompileScriptsOutputDirectory").
                EditorApplication.delayCall += () => action();
            }

            EditorApplication.update += Tick;
        }
    }
}
