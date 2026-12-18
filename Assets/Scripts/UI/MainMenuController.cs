using UnityEngine;
using UnityEngine.UI;

namespace ARFurniture
{
    /// <summary>
    /// Контроллер главного меню приложения «AR-Мебельщик».
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Button startButton;
        [SerializeField] private Button helpButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button closeHelpButton;
        [SerializeField] private GameObject helpModalPanel;

        private void Start()
        {
            if (startButton != null)
                startButton.onClick.AddListener(SceneLoader.LoadARSession);

            if (quitButton != null)
                quitButton.onClick.AddListener(SceneLoader.QuitApplication);

            if (helpButton != null)
                helpButton.onClick.AddListener(() => SetHelpVisible(true));

            if (closeHelpButton != null)
                closeHelpButton.onClick.AddListener(() => SetHelpVisible(false));

            SetHelpVisible(false);
        }

        private void SetHelpVisible(bool visible)
        {
            if (helpModalPanel != null)
                helpModalPanel.SetActive(visible);
        }
    }
}
