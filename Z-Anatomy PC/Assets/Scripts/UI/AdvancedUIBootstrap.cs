using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Zero-prefab-edit bootstrapper that attaches the upgraded runtime UI suite
    /// whenever MainScene loads (whether launched directly or via Splashscreen).
    /// </summary>
    public class AdvancedUIBootstrap : MonoBehaviour
    {
        private static bool initialized;
        private static AdvancedUIBootstrap hostRunner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            if (initialized)
                return;
            initialized = true;

            GameObject runnerGo = new GameObject("AdvancedUIBootstrapRunner");
            DontDestroyOnLoad(runnerGo);
            hostRunner = runnerGo.AddComponent<AdvancedUIBootstrap>();

            SceneManager.sceneLoaded += OnSceneLoaded;
            hostRunner.TryAttachDelayed();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (hostRunner != null)
                hostRunner.TryAttachDelayed();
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
            // Allow scene Awake/Start singletons (GlobalVariables, SearchEngine, PanelsManagement) to finish
            yield return null;
            yield return null;

            if (GlobalVariables.Instance == null)
                yield break;

            if (GameObject.Find("AdvancedUIHost") != null)
                yield break;

            GameObject host = new GameObject("AdvancedUIHost");
            host.AddComponent<UIThemeManager>();
            host.AddComponent<AdvancedToastManager>();
            host.AddComponent<FloatingQuickDock>();
            host.AddComponent<SelectionHUD>();
            host.AddComponent<CommandPaletteUI>();
            host.AddComponent<LexiconSearchEnhancer>();

            yield return new WaitForSecondsRealtime(1.2f);
            if (!ActionControl.blockedInput && AdvancedToastManager.Instance != null)
            {
                AdvancedToastManager.Instance.Show("Press Ctrl+K for Command Palette", ToastSeverity.Info, 3.6f);
            }
        }
    }
}
