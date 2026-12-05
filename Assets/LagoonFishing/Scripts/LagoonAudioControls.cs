using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LagoonFishing
{
    public sealed class LagoonAudioControls : MonoBehaviour
    {
        [SerializeField] private Button launcher;
        [SerializeField] private Button done;
        [SerializeField] private GameObject scrim;
        [SerializeField] private bool pauseGameplay;
        [SerializeField] private Slider music;
        [SerializeField] private Text musicValue;
        [SerializeField] private Slider ambience;
        [SerializeField] private Text ambienceValue;
        [SerializeField] private Slider effects;
        [SerializeField] private Text effectsValue;

        private bool pausedByControls;
        private float previousTimeScale;
        private int closedFrame = -1;

        internal bool BlocksGameplayInput => scrim.activeSelf || Time.frameCount == closedFrame;

        private void Awake()
        {
            scrim.SetActive(false);
            launcher.gameObject.SetActive(true);
        }

        internal void Bind(LagoonAudio audio)
        {
            BindSlider(audio, music, musicValue, LagoonAudioChannel.Music);
            BindSlider(audio, ambience, ambienceValue, LagoonAudioChannel.Ambience);
            BindSlider(audio, effects, effectsValue, LagoonAudioChannel.SoundEffects);
        }

        private static void BindSlider(LagoonAudio audio, Slider slider, Text label, LagoonAudioChannel channel)
        {
            slider.SetValueWithoutNotify(audio.GetVolume(channel));
            label.text = FormatVolume(slider.value);
            slider.onValueChanged.AddListener(value =>
            {
                audio.SetVolume(channel, value);
                label.text = FormatVolume(value);
            });
        }

        private static string FormatVolume(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

        internal void HandleInput()
        {
            if (scrim.activeSelf && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                Close();
        }

        public void Open()
        {
            if (scrim.activeSelf)
                return;

            LagoonAudio.PlayMenuButton();
            if (pauseGameplay)
            {
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                pausedByControls = true;
            }

            scrim.SetActive(true);
            launcher.gameObject.SetActive(false);
            done.Select();
        }

        public void Close()
        {
            if (!scrim.activeSelf)
                return;

            LagoonAudio.PlayMenuButton();
            ClosePanel(restoreSelection: true);
        }

        private void OnDisable()
        {
            if (scrim != null && scrim.activeSelf)
                ClosePanel(restoreSelection: false);
        }

        private void ClosePanel(bool restoreSelection)
        {
            closedFrame = Time.frameCount;
            if (pausedByControls && Time.timeScale == 0f)
                Time.timeScale = previousTimeScale;
            pausedByControls = false;
            scrim.SetActive(false);
            launcher.gameObject.SetActive(true);
            if (restoreSelection && EventSystem.current != null)
                launcher.Select();
            PlayerPrefs.Save();
        }
    }
}
