using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameShell
{
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject instructionsPanel;
        [SerializeField] private GameObject creditsPanel;

        private void Awake()
        {
            ShowMain();
        }

        public void ShowMain()
        {
            ShowOnly(mainPanel);
        }

        public void ShowInstructions()
        {
            ShowOnly(instructionsPanel);
        }

        public void ShowCredits()
        {
            ShowOnly(creditsPanel);
        }

        private void ShowOnly(GameObject selectedPanel)
        {
            SetPanelActive(mainPanel, mainPanel == selectedPanel);
            SetPanelActive(
                instructionsPanel,
                instructionsPanel == selectedPanel
            );
            SetPanelActive(creditsPanel, creditsPanel == selectedPanel);

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null || selectedPanel == null)
                return;

            if (selectedPanel == mainPanel)
                eventSystem.SetSelectedGameObject(eventSystem.firstSelectedGameObject);
            else if (selectedPanel.GetComponentInChildren<Button>() is Button back)
                back.Select();
        }

        private static void SetPanelActive(GameObject panel, bool isActive)
        {
            if (panel != null)
                panel.SetActive(isActive);
        }
    }
}
