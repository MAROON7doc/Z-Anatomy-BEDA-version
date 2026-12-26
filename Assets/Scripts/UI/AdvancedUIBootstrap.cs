using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Zero-prefab-edit bootstrapper mounting the upgraded touch-friendly UI suite
    /// automatically when SkeletonScene loads on Android/Desktop.
    /// </summary>
    public class AdvancedUIBootstrap : MonoBehaviour
    {
        private static bool initialized;
        private static AdvancedUIBootstrap runner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            if (initialized) return;
            initialized = true;

            GameObject go = new GameObject("AdvancedUIBootstrapRunner");
            DontDestroyOnLoad(go);
            runner = go.AddComponent<AdvancedUIBootstrap>();

            SceneManager.sceneLoaded += OnSceneLoaded;
            runner.TryAttachDelayed();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (runner != null)
                runner.TryAttachDelayed();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void TryAttachDelayed()
        {
            StartCoroutine(AttachWhenReady());
        }

        private IEnumerator AttachWhenReady()
        {
            yield return null;
            yield return null;

            if (GlobalVariables.instance == null || MeshManagement.instance == null)
                yield break;

            if (GameObject.Find("AdvancedUIHost") != null)
                yield break;

            GameObject host = new GameObject("AdvancedUIHost");
            host.AddComponent<UIThemeManager>();
            host.AddComponent<AdvancedToastManager>();
            host.AddComponent<FloatingQuickDock>();
            host.AddComponent<SelectionHUD>();
            host.AddComponent<CommandPaletteUI>();
        }
    }
}
