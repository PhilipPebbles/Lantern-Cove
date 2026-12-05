using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LagoonFishing
{
    [DisallowMultipleComponent]
    public sealed class LagoonPauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Button resume;

        private Action returnToMainMenu;
        private GameObject previousSelection;
        private float previousTimeScale;

        internal bool IsOpen { get; private set; }

        internal void Bind(Action returnToMainMenu)
        {
            this.returnToMainMenu = returnToMainMenu;
        }

        internal void Open()
        {
            if (IsOpen)
                return;

            previousSelection = EventSystem.current?.currentSelectedGameObject;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            IsOpen = true;
            panel.SetActive(true);
            resume.Select();
        }

        public void Resume()
        {
            if (!IsOpen)
                return;

            LagoonAudio.PlayMenuButton();
            Close();
        }

        public void ReturnToMainMenu()
        {
            if (!IsOpen)
                return;

            LagoonAudio.PlayMenuButton();
            Close();
            returnToMainMenu?.Invoke();
        }

        internal void Close()
        {
            if (!IsOpen)
                return;

            IsOpen = false;
            Time.timeScale = previousTimeScale;
            if (panel != null)
                panel.SetActive(false);

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(
                    previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
            }
        }

        private void OnDisable()
        {
            Close();
        }
    }
}
