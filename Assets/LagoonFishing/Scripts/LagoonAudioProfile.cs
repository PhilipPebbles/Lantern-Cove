using UnityEngine;

namespace LagoonFishing
{
    [CreateAssetMenu(menuName = "Lagoon Fishing/Audio Profile")]
    public sealed class LagoonAudioProfile : ScriptableObject
    {
        [Header("Looping Clips")]
        [SerializeField] internal AudioClip music;
        [SerializeField] internal AudioClip oceanAmbience;
        [SerializeField] internal AudioClip boatMovement;

        [Header("Fishing")]
        [SerializeField] internal AudioClip cast;
        [SerializeField] internal AudioClip splash;
        [SerializeField] internal AudioClip bite;
        [SerializeField] internal AudioClip reel;
        [SerializeField] internal AudioClip catchSuccess;
        [SerializeField] internal AudioClip catchFailed;

        [Header("Dock and Menu")]
        [SerializeField] internal AudioClip sellFish;
        [SerializeField] internal AudioClip upgradePurchased;
        [SerializeField] internal AudioClip menuButton;

        [Header("Mix Gains at Full Player Volume")]
        [SerializeField, Range(0f, 1f)] internal float musicGain = 0.35f;
        [SerializeField, Range(0f, 1f)] internal float ambienceGain = 0.22f;
        [SerializeField, Range(0f, 1f)] internal float boatGain = 0.14f;
        [SerializeField, Range(0f, 1f)] internal float effectsGain = 0.35f;
    }
}
