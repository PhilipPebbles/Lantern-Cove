using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LagoonFishing
{
    internal enum LagoonAudioChannel { Music, Ambience, SoundEffects }
    internal enum LagoonAudioCue { Cast, Splash, Bite, Reel, Caught, Escaped, Sell, Upgrade, MenuButton }

    [DefaultExecutionOrder(-100)]
    internal sealed class LagoonAudio : MonoBehaviour
    {
        private static readonly string[] VolumeKeys =
        {
            "Lagoon.Audio.Music", "Lagoon.Audio.Ambience", "Lagoon.Audio.SoundEffects"
        };
        private static LagoonAudio instance;
        private readonly float[] volumes = new float[VolumeKeys.Length];
        private LagoonAudioProfile profile;
        private LagoonAudioControls controls;
        private AudioSource music;
        private AudioSource ambience;
        private AudioSource boatLoop;
        private AudioSource effects;
        private Transform boat;
        private Vector3 previousBoatPosition;
        private float boatAudibility;
        private float nextReelSoundAt;
        private Scene configuredScene;

        internal static bool BlocksGameplayInput =>
            instance != null && instance.controls != null && instance.controls.BlocksGameplayInput;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (instance != null)
                return;

            var profile = Resources.Load<LagoonAudioProfile>("LagoonAudioProfile");
            if (profile == null)
                return;

            var audioRoot = new GameObject("Lagoon Audio");
            DontDestroyOnLoad(audioRoot);
            instance = audioRoot.AddComponent<LagoonAudio>();
            instance.Configure(profile);
        }

        private void Configure(LagoonAudioProfile audioProfile)
        {
            profile = audioProfile;
            music = CreateSource("Music", profile.music, true);
            ambience = CreateSource("Ocean Ambience", profile.oceanAmbience, true);
            boatLoop = CreateSource("Boat Movement", profile.boatMovement, true);
            effects = CreateSource("Sound Effects", null, false);
            for (int i = 0; i < volumes.Length; i++)
                volumes[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKeys[i], 1f));
            ApplyVolumes();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private AudioSource CreateSource(string name, AudioClip clip, bool looping)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = looping;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            return source;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                ApplyScene(scene);
        }

        private void Start()
        {
            // Starting Play Mode directly in an open scene still needs its scene audio.
            ApplyScene(SceneManager.GetActiveScene());
        }

        private void ApplyScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || configuredScene == scene)
                return;
            configuredScene = scene;

            bool lagoon = scene.name == "Lagoon";
            bool supportedScene = lagoon || scene.name == "MainMenu";
            controls = null;
            UpdateLoop(music, supportedScene);
            UpdateLoop(ambience, lagoon);
            boatLoop.Stop();
            boatAudibility = 0f;
            boatLoop.volume = 0f;
            boat = null;
            nextReelSoundAt = 0f;

            if (!supportedScene)
                return;

            var hud = lagoon ? FindAnyObjectByType<LagoonFishingHud>() : null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out LagoonAudioControls sceneControls))
                {
                    controls = sceneControls;
                    controls.Bind(this);
                }

                if (lagoon && boat == null && root.TryGetComponent(out LagoonBoatController controller))
                {
                    boat = controller.transform;
                    previousBoatPosition = boat.position;
                }

                foreach (Button button in root.GetComponentsInChildren<Button>(true))
                {
                    if (button.GetComponentInParent<LagoonAudioControls>(true) != null ||
                        button.GetComponentInParent<LagoonPauseMenu>(true) != null ||
                        (hud != null && hud.HasTransactionSound(button)))
                        continue;

                    button.onClick.AddListener(PlayMenuButton);
                }
            }
        }

        private static void UpdateLoop(AudioSource source, bool active)
        {
            if (!active || source.clip == null)
                source.Stop();
            else if (!source.isPlaying)
                source.Play();
        }

        private void Update()
        {
            if (controls != null)
                controls.HandleInput();
        }

        private void LateUpdate()
        {
            float deltaTime = Time.unscaledDeltaTime;
            if (boat == null || boatLoop.clip == null || deltaTime <= 0f)
                return;

            Vector3 movement = boat.position - previousBoatPosition;
            previousBoatPosition = boat.position;
            movement.y = 0f;
            float distance = movement.magnitude;
            bool repositioned = distance > Mathf.Max(1.5f, 10f * deltaTime);
            float speed = repositioned ? 0f : distance / deltaTime;
            float targetAudibility = Mathf.InverseLerp(0.20f, 5f, speed);
            float fadeRate = targetAudibility > boatAudibility ? 1.8f : 1.15f;
            boatAudibility = Mathf.MoveTowards(boatAudibility, targetAudibility, fadeRate * deltaTime);
            ApplyBoatVolume();
            UpdateLoop(boatLoop, boatAudibility > 0f && boatLoop.volume > 0f);
        }

        internal float GetVolume(LagoonAudioChannel channel) => volumes[(int)channel];

        internal void SetVolume(LagoonAudioChannel channel, float value)
        {
            int index = (int)channel;
            volumes[index] = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKeys[index], volumes[index]);
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            music.volume = profile.musicGain * GetVolume(LagoonAudioChannel.Music);
            ambience.volume = profile.ambienceGain * GetVolume(LagoonAudioChannel.Ambience);
            effects.volume = profile.effectsGain * GetVolume(LagoonAudioChannel.SoundEffects);
            ApplyBoatVolume();
        }

        private void ApplyBoatVolume()
        {
            boatLoop.volume = profile.boatGain * GetVolume(LagoonAudioChannel.SoundEffects) * boatAudibility;
        }

        internal static void Play(LagoonAudioCue cue)
        {
            if (instance != null)
                instance.PlayCue(cue);
        }

        internal static void PlayMenuButton() => Play(LagoonAudioCue.MenuButton);

        private void PlayCue(LagoonAudioCue cue)
        {
            AudioClip clip = cue switch
            {
                LagoonAudioCue.Cast => profile.cast,
                LagoonAudioCue.Splash => profile.splash,
                LagoonAudioCue.Bite => profile.bite,
                LagoonAudioCue.Reel => profile.reel,
                LagoonAudioCue.Caught => profile.catchSuccess,
                LagoonAudioCue.Escaped => profile.catchFailed,
                LagoonAudioCue.Sell => profile.sellFish,
                LagoonAudioCue.Upgrade => profile.upgradePurchased,
                _ => profile.menuButton
            };
            if (clip == null || effects.volume <= 0f)
                return;

            if (cue == LagoonAudioCue.Reel)
            {
                float now = Time.unscaledTime;
                if (now < nextReelSoundAt)
                    return;
                nextReelSoundAt = now + Mathf.Max(0.16f, clip.length);
            }
            float gain = cue == LagoonAudioCue.Reel || cue == LagoonAudioCue.MenuButton ? 0.55f : 1f;
            effects.PlayOneShot(clip, gain);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this)
                instance = null;
        }
    }
}
