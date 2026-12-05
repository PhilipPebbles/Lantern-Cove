using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameShell
{
    [DisallowMultipleComponent]
    public sealed class SceneNavigator : MonoBehaviour
    {
        [SerializeField] private GameFlowConfig flowConfig;

        private bool isLoading;

        public void LoadMainMenu()
        {
            if (!ValidateConfig())
                return;

            LoadScene(flowConfig.MainMenuScene);
        }

        public void LoadFirstLevel()
        {
            LoadLevel(0);
        }

        private void LoadLevel(int levelIndex)
        {
            if (!ValidateConfig())
                return;

            if (!flowConfig.TryGetGameplayScene(levelIndex, out string sceneName))
            {
                Debug.LogError(
                    $"No gameplay scene exists at index {levelIndex}.",
                    this
                );
                return;
            }

            LoadScene(sceneName);
        }

        public void ReloadCurrentLevel()
        {
            LoadScene(SceneManager.GetActiveScene().name);
        }

        private void LoadScene(string sceneName)
        {
            if (isLoading)
                return;

            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError("Cannot load an empty scene name.", this);
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError(
                    $"Scene '{sceneName}' is not included in the Build Profile.",
                    this
                );
                return;
            }

            RestoreGlobalState();

            isLoading = true;
            SceneManager.LoadSceneAsync(
                sceneName,
                LoadSceneMode.Single
            );
        }

        public void QuitGame()
        {
            RestoreGlobalState();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private bool ValidateConfig()
        {
            if (flowConfig != null)
                return true;

            Debug.LogError(
                "SceneNavigator needs a GameFlowConfig.",
                this
            );
            return false;
        }

        private static void RestoreGlobalState()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}
