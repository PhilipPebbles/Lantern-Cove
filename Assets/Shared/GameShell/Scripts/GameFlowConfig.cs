using UnityEngine;

namespace GameShell
{
    [CreateAssetMenu(
        fileName = "GameFlowConfig",
        menuName = "Game Shell/Game Flow Config"
    )]
    public sealed class GameFlowConfig : ScriptableObject
    {
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private string[] gameplayScenes = new string[0];

        public string MainMenuScene => mainMenuScene;

        public bool TryGetGameplayScene(int index, out string sceneName)
        {
            sceneName = null;

            if (gameplayScenes == null ||
                index < 0 ||
                index >= gameplayScenes.Length)
            {
                return false;
            }

            sceneName = gameplayScenes[index];
            return !string.IsNullOrWhiteSpace(sceneName);
        }
    }
}
