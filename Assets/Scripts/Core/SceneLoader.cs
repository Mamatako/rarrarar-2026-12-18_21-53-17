using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARFurniture
{
    /// <summary>
    /// Централизованная навигация между сценами Главного меню и AR-сессии.
    /// </summary>
    public static class SceneLoader
    {
        public const string MainMenuSceneName = "MainMenu";
        public const string ARSceneName = "ARFurnitureScene";

        public static void LoadMainMenu()
        {
            if (ARAudioManager.Instance != null)
                ARAudioManager.Instance.PlayUIClick();

            SceneManager.LoadScene(MainMenuSceneName);
        }

        public static void LoadARSession()
        {
            if (ARAudioManager.Instance != null)
                ARAudioManager.Instance.PlayUIClick();

            SceneManager.LoadScene(ARSceneName);
        }

        public static void QuitApplication()
        {
            if (ARAudioManager.Instance != null)
                ARAudioManager.Instance.PlayUIClick();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
