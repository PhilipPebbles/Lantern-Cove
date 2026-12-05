using System.Collections.Generic;
using GameShell;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace LagoonFishing
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SceneNavigator))]
    [DefaultExecutionOrder(-50)]
    public sealed class LagoonFishingSession : MonoBehaviour
    {
        [SerializeField] private LagoonBoatController boat;
        [SerializeField] private LagoonFishingHud hud;
        [SerializeField] private LagoonPauseMenu pauseMenu;
        [SerializeField] private LagoonBobber bobber;
        [SerializeField] private Material markerMaterial;
        [SerializeField] private Vector3 dockApproach = new Vector3(0f, 0.07f, 1.2f);
        [SerializeField, Min(0.1f)] private float dockRadius = 2f;
        [SerializeField, Min(0.1f)] private float hotspotRadius = 2.1f;
        [SerializeField, Min(1f)] private float hotspotMinimumStaySeconds = 20f;
        [SerializeField, Min(1f)] private float hotspotMaximumStaySeconds = 30f;
        [SerializeField] private Vector3[] hotspotLocations;
        [SerializeField, Min(0f)] private float offshoreDistanceFromDock = 9.5f;
        [SerializeField, Min(0f)] private float deepDistanceFromDock = 24f;
        [SerializeField, Tooltip("Fish models in small, medium, large order.")]
        private GameObject[] hotspotFishPrefabs;
        [SerializeField, Tooltip("Scene fish schools in shallow, offshore, deep order.")]
        private Transform[] hotspotFishSchools;
        [SerializeField] private Transform reefFishSchool;

        [Header("Hotspot Foam")]
        [SerializeField] private Material hotspotFoamMaterial;
        [SerializeField, Range(0f, 1f), Tooltip("Peak opacity of the foam ripples.")]
        private float rippleBrightness = 0.95f;
        [SerializeField, Min(0.01f)] private float rippleWidth = 0.15f;
        [SerializeField, Min(0.1f), Tooltip("Outer radius of the visual ripples. The fishing radius is separate.")]
        private float rippleRadius = 2.25f;
        [SerializeField, Min(0.05f), Tooltip("Expansion cycles per second for each ripple.")]
        private float rippleExpansionSpeed = 0.65f;
        [SerializeField, Range(1, 6)] private int rippleRingCount = 3;

        private const int RingSegments = 64;
        private const float NavigationTextInterval = 0.125f;
        private static readonly int FoamBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly System.Func<float> RollFish = () => Random.value;
        private static readonly string[] CompassDirections = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        private readonly LagoonRun run = new LagoonRun();
        private readonly Hotspot[] hotspots =
        {
            new Hotspot(LagoonHotspotTier.Shallow),
            new Hotspot(LagoonHotspotTier.Offshore),
            new Hotspot(LagoonHotspotTier.Deep)
        };
        private SceneNavigator navigator;
        private MaterialPropertyBlock foamProperties;
        private Color foamColor;
        private float ripplePhase = 0.13f;
        private bool shopOpen;
        private string feedback = string.Empty;
        private float feedbackUntil;
        private float castStartedAt;
        private float nextNavigationTextUpdate;
        private string navigationText = string.Empty;
        private bool navigationTextForDock;

        private bool IsLineOut => run.IsWaitingForBite || run.IsFishing;
        private Vector3 LineOrigin => boat.transform.TransformPoint(new Vector3(0f, 0.95f, 0.75f));

        private void Start()
        {
            if (boat == null || hud == null || pauseMenu == null || bobber == null || markerMaterial == null ||
                hotspotLocations == null || hotspotLocations.Length == 0)
            {
                Debug.LogError("Lagoon Fishing needs a boat, HUD, pause menu, bobber, marker material and at least one water location.", this);
                enabled = false;
                return;
            }

            navigator = GetComponent<SceneNavigator>();
            if (!hud.Bind(SellFish, BuyUpgrade, LeaveDock,
                navigator.ReloadCurrentLevel, navigator.LoadMainMenu))
            {
                enabled = false;
                return;
            }
            pauseMenu.Bind(navigator.LoadMainMenu);
            bobber.Hide();
            InitializeHotspots();
            LineRenderer dockRing = CreateRing("Dock approach", dockRadius, 0.075f);
            dockRing.transform.position = dockApproach;

            UpdateHotspotFoam(0f);
            hud.Render(run, GetNavigationText(Time.time, false), string.Empty, false);
        }

        private void Update()
        {
            if (run.IsComplete || LagoonAudio.BlocksGameplayInput)
                return;

            Keyboard keyboard = Keyboard.current;
            bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            if (pauseMenu.IsOpen)
            {
                if (escape)
                    pauseMenu.Resume();
                return;
            }
            if (escape && !shopOpen)
            {
                LagoonAudio.PlayMenuButton();
                OpenPauseMenu();
                return;
            }

            float now = Time.time;
            UpdateHotspotFoam(Time.deltaTime);
            UpdateHotspots(now);
            bool atDock = IsWithin(dockApproach, dockRadius);
            Hotspot atHotspot = GetHotspotAtBoat();
            bool needsRodUpgrade = atHotspot != null && !run.CanFishAt(atHotspot.Tier);
            if (shopOpen)
            {
                if (escape)
                {
                    LagoonAudio.PlayMenuButton();
                    LeaveDock();
                }
            }
            else if (run.IsWaitingForBite)
            {
                if (run.TickCast(Time.deltaTime, RollFish))
                    LagoonAudio.Play(LagoonAudioCue.Bite);
            }
            else if (run.IsFishing)
            {
                LagoonCatchResult result = run.TickCatch(Time.deltaTime);
                if (result == LagoonCatchResult.None && keyboard != null && keyboard.eKey.wasPressedThisFrame)
                {
                    result = run.PressCatch();
                    if (result == LagoonCatchResult.None)
                        LagoonAudio.Play(LagoonAudioCue.Reel);
                }
                FinishCatch(result);
            }
            else if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            {
                if (atDock)
                {
                    LagoonAudio.PlayMenuButton();
                    shopOpen = true;
                    boat.SetControlsLocked(true);
                    feedback = string.Empty;
                }
                else if (needsRodUpgrade)
                    ShowFeedback(atHotspot.LockedFeedback);
                else if (atHotspot != null && run.StartCast(Random.value, atHotspot.Tier))
                    CastBobber(now, atHotspot.Location);
            }

            if (IsLineOut && bobber.Animate(LineOrigin, run.IsFishing, now - castStartedAt))
                LagoonAudio.Play(LagoonAudioCue.Splash);

            string prompt;
            if (run.IsFishing)
                prompt = string.Empty;
            else if (run.IsWaitingForBite)
                prompt = "Wait for the bobber to dip.";
            else if (atDock)
                prompt = run.IsCargoFull ? "Cargo full  |  E  Open dock shop" : "E  Open dock shop";
            else if (run.IsCargoFull)
                prompt = GetNavigationText(now, true);
            else if (atHotspot != null)
                prompt = needsRodUpgrade ? atHotspot.LockedPrompt : atHotspot.CastPrompt;
            else
                prompt = GetNavigationText(now, false);

            hud.Render(run, prompt, shopOpen || now < feedbackUntil ? feedback : string.Empty, shopOpen);
        }

        public void OpenPauseMenu()
        {
            if (!isActiveAndEnabled || navigator == null || run.IsComplete || LagoonAudio.BlocksGameplayInput)
                return;

            pauseMenu.Open();
        }

        private void CastBobber(float now, Vector3 center)
        {
            boat.SetControlsLocked(true);
            feedback = string.Empty;
            castStartedAt = now;

            Vector3 awayFromBoat = center - boat.transform.position;
            awayFromBoat.y = 0f;
            if (awayFromBoat.sqrMagnitude < 0.36f)
                awayFromBoat = boat.transform.right;

            Vector3 landing = center + awayFromBoat.normalized * (hotspotRadius * 0.72f);
            bobber.Cast(LineOrigin, landing);
            LagoonAudio.Play(LagoonAudioCue.Cast);
        }

        private void FinishCatch(LagoonCatchResult result)
        {
            if (result == LagoonCatchResult.None)
                return;

            bobber.Hide();
            boat.SetControlsLocked(false);
            string fishName = run.CurrentFish.ToString().ToLowerInvariant();
            if (result == LagoonCatchResult.Escaped)
            {
                LagoonAudio.Play(LagoonAudioCue.Escaped);
                ShowFeedback($"The {fishName} fish escaped. Try another cast.");
                return;
            }

            string cargoNotice = run.IsCargoFull ? " Cargo full!" : string.Empty;
            LagoonAudio.Play(LagoonAudioCue.Caught);
            ShowFeedback($"Caught {fishName} fish (${LagoonRun.GetFishValue(run.CurrentFish)}).{cargoNotice}");
        }

        private void SellFish()
        {
            if (!shopOpen || run.IsComplete)
                return;

            int fishCount = run.CargoUsed;
            int proceeds = run.SellAll();
            if (proceeds > 0)
                LagoonAudio.Play(LagoonAudioCue.Sell);
            ShowFeedback(proceeds > 0 ? $"Sold {fishCount} fish for ${proceeds}." : "Catch some fish to sell.");
        }

        private void BuyUpgrade(LagoonUpgrade upgrade)
        {
            if (!shopOpen || run.IsComplete)
                return;

            string upgradeName = LagoonFishingHud.GetUpgradeName(upgrade);
            int level = run.GetUpgradeLevel(upgrade);
            if (level == LagoonRun.MaxUpgradeLevel)
            {
                ShowFeedback($"{upgradeName} is at max level.");
                return;
            }

            int nextLevel = level + 1;
            int price = LagoonRun.GetUpgradePrice(upgrade, nextLevel);
            if (!run.TryBuy(upgrade))
            {
                ShowFeedback($"You need ${price - run.Money} more for {upgradeName.ToLowerInvariant()}.");
                return;
            }

            if (upgrade == LagoonUpgrade.Speed)
                boat.SetSpeedMultiplier(LagoonRun.GetSpeedMultiplier(nextLevel));

            LagoonAudio.Play(LagoonAudioCue.Upgrade);
            ShowFeedback($"Bought {upgradeName} Lv. {nextLevel} for ${price}.");
            if (run.IsComplete)
            {
                shopOpen = false;
                hud.Render(run, string.Empty, feedback, false);
            }
        }

        private void LeaveDock()
        {
            if (!shopOpen || run.IsComplete)
                return;
            shopOpen = false;
            boat.SetControlsLocked(false);
        }

        private void ShowFeedback(string message)
        {
            feedback = message;
            feedbackUntil = Time.time + 3f;
        }

        private bool IsWithin(Vector3 point, float radius)
        {
            Vector3 offset = boat.transform.position - point;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        private string GetSailingPrompt()
        {
            string prompt = string.Empty;
            foreach (Hotspot hotspot in hotspots)
            {
                if (hotspot.Locations.Count == 0)
                    continue;
                if (prompt.Length > 0)
                    prompt += "  |  ";
                prompt += $"{hotspot.Tier} {GetDirectionAndDistance(hotspot.Location)}";
            }
            return prompt;
        }

        private string GetNavigationText(float now, bool toDock)
        {
            if (now >= nextNavigationTextUpdate || toDock != navigationTextForDock)
            {
                navigationText = toDock
                    ? $"Cargo full  |  Dock {GetDirectionAndDistance(dockApproach)}"
                    : GetSailingPrompt();
                navigationTextForDock = toDock;
                nextNavigationTextUpdate = now + NavigationTextInterval;
            }
            return navigationText;
        }

        private string GetDirectionAndDistance(Vector3 point)
        {
            Vector3 offset = point - boat.transform.position;
            offset.y = 0f;
            float bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            int sector = Mathf.FloorToInt(Mathf.Repeat(bearing + 22.5f, 360f) / 45f);
            int distance = Mathf.CeilToInt(offset.magnitude);
            return $"{CompassDirections[sector]} {distance}m";
        }

        private Hotspot GetHotspotAtBoat()
        {
            Hotspot closest = null;
            float closestSquared = hotspotRadius * hotspotRadius;
            foreach (Hotspot hotspot in hotspots)
            {
                if (hotspot.Locations.Count == 0)
                    continue;
                Vector3 offset = boat.transform.position - hotspot.Location;
                offset.y = 0f;
                if (offset.sqrMagnitude <= closestSquared)
                {
                    closest = hotspot;
                    closestSquared = offset.sqrMagnitude;
                }
            }
            return closest;
        }

        private void OnDisable()
        {
            if (pauseMenu != null)
                pauseMenu.Close();
        }

        private void OnDestroy()
        {
            foreach (Hotspot hotspot in hotspots)
                hotspot.School?.Dispose();
        }

        private void InitializeHotspots()
        {
            float deepDistance = Mathf.Max(offshoreDistanceFromDock, deepDistanceFromDock);
            foreach (Vector3 location in hotspotLocations)
            {
                float distanceSquared = DistanceFromDockSquared(location);
                LagoonHotspotTier tier = distanceSquared >= deepDistance * deepDistance
                    ? LagoonHotspotTier.Deep
                    : distanceSquared >= offshoreDistanceFromDock * offshoreDistanceFromDock
                        ? LagoonHotspotTier.Offshore
                        : LagoonHotspotTier.Shallow;
                List<Vector3> locations = hotspots[(int)tier].Locations;
                if (!locations.Contains(location))
                    locations.Add(location);
            }

            if (hotspotFoamMaterial != null)
            {
                foamProperties = new MaterialPropertyBlock();
                foamColor = hotspotFoamMaterial.GetColor(FoamBaseColor);
            }
            else
            {
                Debug.LogWarning("Assign the hotspot foam material to show fishing ripples.", this);
            }

            LagoonHotspotSchool modelSource = null;
            foreach (Hotspot hotspot in hotspots)
            {
                int tierIndex = (int)hotspot.Tier;
                Transform school = hotspotFishSchools != null && tierIndex < hotspotFishSchools.Length
                    ? hotspotFishSchools[tierIndex] : null;
                if (hotspot.Locations.Count == 0)
                {
                    if (school != null)
                        school.gameObject.SetActive(false);
                    continue;
                }

                if (hotspot.Tier != LagoonHotspotTier.Shallow)
                    hotspot.Locations.Sort((a, b) => DistanceFromDockSquared(a).CompareTo(DistanceFromDockSquared(b)));
                if (hotspotFoamMaterial != null)
                {
                    hotspot.Foam = new GameObject($"{hotspot.Tier} hotspot foam").transform;
                    hotspot.Foam.SetParent(transform, false);
                }
                if (school != null && hotspotFishPrefabs != null && hotspotFishPrefabs.Length == 3)
                {
                    hotspot.School = new LagoonHotspotSchool(school, hotspotFishPrefabs,
                        markerMaterial, modelSource == null ? reefFishSchool : null, modelSource);
                    modelSource ??= hotspot.School;
                }

                SetHotspotLocation(hotspot, hotspot.Locations[0], Time.time);
            }
        }

        private float DistanceFromDockSquared(Vector3 location)
        {
            Vector3 offset = location - dockApproach;
            offset.y = 0f;
            return offset.sqrMagnitude;
        }

        private void SetHotspotLocation(Hotspot hotspot, Vector3 location, float now)
        {
            hotspot.Location = location;
            nextNavigationTextUpdate = 0f;
            if (hotspot.Foam != null)
                hotspot.Foam.position = location;
            hotspot.School?.SetHotspot(location, hotspotRadius, hotspot.Tier);
            float maximum = Mathf.Max(hotspotMinimumStaySeconds, hotspotMaximumStaySeconds);
            hotspot.RelocateAt = now + Random.Range(hotspotMinimumStaySeconds, maximum);
        }

        private void UpdateHotspots(float now)
        {
            foreach (Hotspot hotspot in hotspots)
            {
                hotspot.School?.Update(Time.deltaTime);
                if (shopOpen || IsLineOut || hotspot.Locations.Count < 2 || now < hotspot.RelocateAt ||
                    IsWithin(hotspot.Location, hotspotRadius + 1f))
                    continue;

                if (hotspot.Unvisited.Count == 0)
                {
                    foreach (Vector3 location in hotspot.Locations)
                    {
                        if (!location.Equals(hotspot.Location))
                            hotspot.Unvisited.Add(location);
                    }
                }

                int choice = Random.Range(0, hotspot.Unvisited.Count);
                SetHotspotLocation(hotspot, hotspot.Unvisited[choice], now);
                hotspot.Unvisited.RemoveAt(choice);
            }
        }

        private void UpdateHotspotFoam(float deltaTime)
        {
            ripplePhase = Mathf.Repeat(ripplePhase + deltaTime * rippleExpansionSpeed, 1f);
            foreach (Hotspot hotspot in hotspots)
            {
                if (hotspot.Foam != null)
                    UpdateFoamRipples(hotspot);
            }
        }

        private void UpdateFoamRipples(Hotspot hotspot)
        {
            int count = Mathf.Clamp(rippleRingCount, 1, 6);
            while (hotspot.Ripples.Count < count)
                hotspot.Ripples.Add(CreateFoamRipple(hotspot.Foam, hotspot.Ripples.Count));

            for (int i = 0; i < hotspot.Ripples.Count; i++)
            {
                LineRenderer ripple = hotspot.Ripples[i];
                ripple.enabled = i < count;
                if (!ripple.enabled)
                    continue;

                float age = Mathf.Repeat(ripplePhase + (float)i / count, 1f);
                float radius = rippleRadius * Mathf.Lerp(0.43f, 1f, age);
                ripple.transform.localScale = new Vector3(radius, 1f, radius);
                ripple.widthMultiplier = rippleWidth * Mathf.Lerp(1f, 0.70f, age);

                float appear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.11f, age));
                float fade = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.27f, 1f, age));
                Color tint = foamColor;
                tint.a *= rippleBrightness * appear * fade;
                foamProperties.SetColor(FoamBaseColor, tint);
                ripple.SetPropertyBlock(foamProperties);
            }
        }

        private LineRenderer CreateFoamRipple(Transform foam, int index)
        {
            var ripple = new GameObject($"Foam ripple {index + 1}").AddComponent<LineRenderer>();
            ripple.transform.SetParent(foam, false);
            ripple.sharedMaterial = hotspotFoamMaterial;
            ripple.useWorldSpace = false;
            ripple.loop = true;
            ripple.alignment = LineAlignment.View;
            ripple.shadowCastingMode = ShadowCastingMode.Off;
            ripple.receiveShadows = false;
            ripple.positionCount = RingSegments;

            // Bake a slightly different outline for each ripple without using the gameplay random stream.
            float phase = index * 1.71f;
            var points = new Vector3[RingSegments];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * 2f * Mathf.PI / points.Length;
                float radius = 1f + Mathf.Sin(angle * 3f + phase) * 0.036f
                    + Mathf.Sin(angle * 5f - phase) * 0.025f + Mathf.Sin(angle * 8f + phase) * 0.012f;
                points[i] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }
            ripple.SetPositions(points);
            ripple.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.92f), new Keyframe(0.17f, 1.14f),
                new Keyframe(0.37f, 0.54f), new Keyframe(0.54f, 1.02f),
                new Keyframe(0.70f, 0.64f), new Keyframe(0.86f, 1.13f), new Keyframe(1f, 0.92f));
            return ripple;
        }

        private LineRenderer CreateRing(string markerName, float radius, float width)
        {
            var marker = new GameObject(markerName);
            marker.transform.SetParent(transform, false);
            LineRenderer line = marker.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = markerMaterial;
            line.positionCount = RingSegments;

            var points = new Vector3[RingSegments];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * 2f * Mathf.PI / points.Length;
                points[i] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }
            line.SetPositions(points);
            return line;
        }

        private sealed class Hotspot
        {
            public readonly LagoonHotspotTier Tier;
            public readonly string CastPrompt;
            public readonly string LockedPrompt;
            public readonly string LockedFeedback;
            public readonly List<Vector3> Locations = new List<Vector3>();
            public readonly List<Vector3> Unvisited = new List<Vector3>();
            public readonly List<LineRenderer> Ripples = new List<LineRenderer>();
            public Vector3 Location;
            public float RelocateAt;
            public Transform Foam;
            public LagoonHotspotSchool School;

            public Hotspot(LagoonHotspotTier tier)
            {
                Tier = tier;
                CastPrompt = $"E  Cast your line  |  {tier} hotspot";
                int requiredLevel = LagoonRun.GetRequiredRodLevel(tier);
                if (requiredLevel > 0)
                {
                    LockedPrompt = $"{tier} hotspot  |  Requires Fishing Rod Lv. {requiredLevel}";
                    LockedFeedback = $"{tier} needs Fishing Rod Lv. {requiredLevel}. Upgrade at the dock.";
                }
            }
        }
    }
}
