# Lantern Cove

Lantern Cove is a single-player arcade fishing game by Philip Pebbles. Sail a tropical lagoon, reel in fish, and sell your catch at the dock. Max out your fishing rod, boat speed, and cargo capacity to win.

## Download and Play

1. Download [LanternCove-Windows.zip](https://github.com/PhilipPebbles/Lantern-Cove/releases/download/v1.0.0/LanternCove-Windows.zip).
2. Extract the entire ZIP, then launch `LanternCove.exe` from the extracted folder.

The ZIP contains everything needed to play on 64-bit Windows. Unity and separate asset imports are only needed when running from source.

## Run from Source

The public source checkout omits third-party originals with redistribution restrictions. The Windows build includes those assets where their licenses permit compiled distribution.

1. Open the project in Unity Hub with Unity 6 (`6000.5.2f1`).
2. Import [Floreswa's Low Poly Fish v1.0](https://assetstore.unity.com/packages/3d/characters/animals/fish/low-poly-fish-339618) from **Window → Package Manager → My Assets**. Keep its default path, `Assets/Floreswa`, so the existing fish prefab references resolve.
3. Open [MainMenu.unity](Assets/Scenes/MainMenu.unity), press **Play**, and choose **Set sail**.

## Controls

- **WASD** or **arrow keys** to steer.
- **E** in a fishing ripple to cast. Tap **E** repeatedly after a bite to reel in.
- **E** inside the dock ring opens the shop. **Esc** closes the shop or pauses sailing.

Built with Unity URP and a [custom water shader](Assets/Shaders/Water/LagoonWater.shadergraph) for depth-based color, caustics, and shoreline foam. See **Credits** in the main menu for asset and audio attribution, including **Lagoon Breeze** by Codex.

<details>
<summary>Optional sound effects</summary>

The project can run with only the included music and interface sounds. To restore the other cues, import the clips from [REEBOO Labs](https://reeboolabs.itch.io/cozy-life-sim-sfx-free-sample) and [Mixkit](https://mixkit.co/free-sound-effects/) and assign them in [Lagoon Audio Profile](Assets/LagoonFishing/Resources/LagoonAudioProfile.asset).

| Profile field | Clip |
| --- | --- |
| Ocean Ambience | `mixkit-sea-waves-loop-1196.wav` |
| Boat Movement | `mixkit-motorboat-on-the-sea-1183.wav` |
| Cast | `rod_cast_01.wav` |
| Splash | `lure_plop_01.wav` |
| Bite | `fish_bite_01.wav` |
| Reel | `reel_in_01.wav` |
| Catch Success | `catch_fanfare_01.wav` |
| Sell Fish | `mixkit-clinking-coins-1993.wav` |
| Upgrade Purchased | `mixkit-quick-win-video-game-notification-269.wav` |
| Menu Button | `mixkit-classic-click-1117.wav` |

</details>
