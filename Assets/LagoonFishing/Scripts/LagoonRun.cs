using System;
using System.Collections.Generic;

namespace LagoonFishing
{
    public enum LagoonFish
    {
        Small,
        Medium,
        Large
    }

    public enum LagoonHotspotTier
    {
        Shallow,
        Offshore,
        Deep
    }

    public enum LagoonUpgrade
    {
        Rod,
        Speed,
        Cargo
    }

    public enum LagoonCatchResult
    {
        None,
        Caught,
        Escaped
    }

    /// <summary>
    /// Owns the mutable, Unity-independent state for one Lagoon Fishing run.
    /// Location checks (fishing spot, dock, and upgrade shop) remain the
    /// responsibility of the Unity-facing gameplay code.
    /// </summary>
    public sealed class LagoonRun
    {
        public const int MaxUpgradeLevel = 3;

        private const float DefaultCatchTimeLimit = 4f;
        private const int BasicRodUnitsPerPress = 2;
        private const float SmallFishDecayPerSecond = 0.04f;
        private const float MediumFishDecayPerSecond = 0.08f;
        private const float LargeFishDecayPerSecond = 0.12f;

        private static readonly int[] RodPrices = { 6, 17, 32 };
        private static readonly int[] SpeedPrices = { 8, 19, 35 };
        private static readonly int[] CargoPrices = { 9, 21, 38 };
        private static readonly float[] SpeedByLevel = { 1f, 1.25f, 1.45f, 1.65f };
        private static readonly int[] CapacityByLevel = { 4, 6, 8, 10 };
        private static readonly (float Min, float Max)[] BiteWaitByLevel =
        {
            (3f, 6f), (2.5f, 4.5f), (1.75f, 3.5f), (1.25f, 2.75f)
        };

        private readonly Dictionary<LagoonFish, int> fishCounts =
            new Dictionary<LagoonFish, int>
            {
                { LagoonFish.Small, 0 },
                { LagoonFish.Medium, 0 },
                { LagoonFish.Large, 0 }
            };

        private readonly int[] upgradeLevels = new int[Enum.GetValues(typeof(LagoonUpgrade)).Length];

        private float catchProgressUnits;
        private float smallFishCutoff;
        private float mediumFishCutoff;

        public int Money { get; private set; }

        internal int EconomyVersion { get; private set; }

        public int CargoUsed { get; private set; }

        public int CargoCapacity => GetCargoCapacity(GetUpgradeLevel(LagoonUpgrade.Cargo));

        public bool IsWaitingForBite { get; private set; }

        public bool IsFishing { get; private set; }

        public bool IsComplete => upgradeLevels[(int)LagoonUpgrade.Rod] == MaxUpgradeLevel &&
            upgradeLevels[(int)LagoonUpgrade.Speed] == MaxUpgradeLevel &&
            upgradeLevels[(int)LagoonUpgrade.Cargo] == MaxUpgradeLevel;

        public bool IsCargoFull =>
            CargoUsed + (IsWaitingForBite || IsFishing ? 1 : 0) >= CargoCapacity;

        /// <summary>
        /// The active fish, or the most recently attempted fish when a catch
        /// is no longer active. Check IsFishing before treating it as active.
        /// </summary>
        public LagoonFish CurrentFish { get; private set; }

        public float CatchProgress => Math.Max(
            0f,
            Math.Min(
                1f,
                catchProgressUnits / GetRequiredProgress(CurrentFish)
            )
        );

        public float CatchTimeRemaining { get; private set; }

        public float CatchTimeLimit { get; } = DefaultCatchTimeLimit;

        public float BiteTimeRemaining { get; private set; }

        public int GetFishCount(LagoonFish fish)
        {
            ValidateFish(fish);
            return fishCounts[fish];
        }

        public static int GetFishValue(LagoonFish fish)
        {
            switch (fish)
            {
                case LagoonFish.Small:
                    return 3;
                case LagoonFish.Medium:
                    return 6;
                case LagoonFish.Large:
                    return 11;
                default:
                    throw new ArgumentOutOfRangeException(nameof(fish));
            }
        }

        public static int GetUpgradePrice(LagoonUpgrade upgrade, int purchaseLevel)
        {
            if (purchaseLevel < 1 || purchaseLevel > MaxUpgradeLevel)
                throw new ArgumentOutOfRangeException(nameof(purchaseLevel));

            switch (upgrade)
            {
                case LagoonUpgrade.Rod:
                    return RodPrices[purchaseLevel - 1];
                case LagoonUpgrade.Speed:
                    return SpeedPrices[purchaseLevel - 1];
                case LagoonUpgrade.Cargo:
                    return CargoPrices[purchaseLevel - 1];
                default:
                    throw new ArgumentOutOfRangeException(nameof(upgrade));
            }
        }

        public static int GetCargoCapacity(int level) => CapacityByLevel[level];

        public static float GetSpeedMultiplier(int level) => SpeedByLevel[level];

        public static int GetRodUnitsPerPress(int level) => BasicRodUnitsPerPress + level;

        public static (float Min, float Max) GetBiteWait(int level) => BiteWaitByLevel[level];

        internal static int GetRequiredRodLevel(LagoonHotspotTier tier) => tier switch
        {
            LagoonHotspotTier.Shallow => 0,
            LagoonHotspotTier.Offshore => 1,
            LagoonHotspotTier.Deep => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };

        internal bool CanFishAt(LagoonHotspotTier tier) =>
            GetUpgradeLevel(LagoonUpgrade.Rod) >= GetRequiredRodLevel(tier);

        public int GetUpgradeLevel(LagoonUpgrade upgrade)
        {
            ValidateUpgrade(upgrade);
            return upgradeLevels[(int)upgrade];
        }

        /// <summary>
        /// Reserves a cargo slot and locks in the hotspot odds. Rod level sets the bite wait.
        /// </summary>
        public bool StartCast(float waitRoll, LagoonHotspotTier tier)
        {
            bool hasRequiredRod = CanFishAt(tier);
            ValidateUnitRoll(waitRoll, nameof(waitRoll));

            if (!hasRequiredRod || IsWaitingForBite || IsFishing || IsCargoFull || IsComplete)
                return false;

            var (minimum, maximum) = GetBiteWait(GetUpgradeLevel(LagoonUpgrade.Rod));

            (smallFishCutoff, mediumFishCutoff) = tier switch
            {
                LagoonHotspotTier.Shallow => (0.75f, 0.95f),
                LagoonHotspotTier.Offshore => (0.40f, 0.85f),
                _ => (0.15f, 0.62f)
            };
            catchProgressUnits = 0;
            CatchTimeRemaining = 0f;
            BiteTimeRemaining = minimum + (maximum - minimum) * waitRoll;
            IsWaitingForBite = true;
            return true;
        }

        /// <summary>
        /// Advances the bite timer. rollFish is invoked exactly once, only
        /// when the bite occurs, and must return a value from zero to one.
        /// Returns true on the one tick that transitions into reeling.
        /// </summary>
        public bool TickCast(float deltaSeconds, Func<float> rollFish)
        {
            ValidateDeltaTime(deltaSeconds);

            if (!IsWaitingForBite)
                return false;

            if (rollFish == null)
                throw new ArgumentNullException(nameof(rollFish));

            BiteTimeRemaining = Math.Max(
                0f,
                BiteTimeRemaining - deltaSeconds
            );

            if (BiteTimeRemaining > 0f)
                return false;

            float rarityRoll = rollFish();
            ValidateUnitRoll(rarityRoll, nameof(rarityRoll));
            BeginCatch(rarityRoll);
            return true;
        }

        /// <summary>
        /// Applies one catch-button press. Base catches require 6, 10, or 13
        /// presses without decay, and each Rod level adds progress per press.
        /// </summary>
        public LagoonCatchResult PressCatch()
        {
            if (!IsFishing)
                return LagoonCatchResult.None;

            int target = GetRequiredProgress(CurrentFish);
            int progressPerPress = GetRodUnitsPerPress(GetUpgradeLevel(LagoonUpgrade.Rod));

            catchProgressUnits = Math.Min(
                target,
                catchProgressUnits + progressPerPress
            );

            if (catchProgressUnits < target)
                return LagoonCatchResult.None;

            fishCounts[CurrentFish]++;
            CargoUsed++;
            EconomyVersion++;
            IsFishing = false;
            return LagoonCatchResult.Caught;
        }

        /// <summary>
        /// Advances the catch timer and continuously drains catch progress.
        /// A catch escapes when the remaining time reaches zero before its
        /// progress bar is filled.
        /// </summary>
        public LagoonCatchResult TickCatch(float deltaSeconds)
        {
            ValidateDeltaTime(deltaSeconds);

            if (!IsFishing)
                return LagoonCatchResult.None;

            // Only simulate decay during the portion of this tick in which
            // the catch is still active. This keeps one large tick equivalent
            // to several smaller ticks, including at the timeout boundary.
            float activeDelta = Math.Min(
                deltaSeconds,
                CatchTimeRemaining
            );
            float normalizedDecay =
                GetProgressDecayPerSecond(CurrentFish) * activeDelta;
            int target = GetRequiredProgress(CurrentFish);
            catchProgressUnits = Math.Max(
                0f,
                catchProgressUnits - normalizedDecay * target
            );

            CatchTimeRemaining = Math.Max(
                0f,
                CatchTimeRemaining - deltaSeconds
            );

            if (CatchTimeRemaining > 0f)
                return LagoonCatchResult.None;

            IsFishing = false;
            return LagoonCatchResult.Escaped;
        }

        /// <summary>
        /// Sells the entire cargo and returns the money earned by this sale.
        /// </summary>
        public int SellAll()
        {
            if (CargoUsed == 0)
                return 0;

            int earnings = 0;

            foreach (LagoonFish fish in Enum.GetValues(typeof(LagoonFish)))
            {
                earnings += fishCounts[fish] * GetFishValue(fish);
                fishCounts[fish] = 0;
            }

            CargoUsed = 0;
            Money += earnings;
            EconomyVersion++;
            return earnings;
        }

        public bool TryBuy(LagoonUpgrade upgrade)
        {
            int currentLevel = GetUpgradeLevel(upgrade);
            if (currentLevel == MaxUpgradeLevel)
                return false;

            int nextLevel = currentLevel + 1;
            int price = GetUpgradePrice(upgrade, nextLevel);
            if (Money < price)
                return false;

            Money -= price;
            upgradeLevels[(int)upgrade] = nextLevel;
            EconomyVersion++;

            return true;
        }

        private static int GetRequiredProgress(LagoonFish fish)
        {
            switch (fish)
            {
                case LagoonFish.Small:
                    return 6 * BasicRodUnitsPerPress;
                case LagoonFish.Medium:
                    return 10 * BasicRodUnitsPerPress;
                case LagoonFish.Large:
                    return 13 * BasicRodUnitsPerPress;
                default:
                    throw new ArgumentOutOfRangeException(nameof(fish));
            }
        }

        private void BeginCatch(float rarityRoll)
        {
            if (rarityRoll < smallFishCutoff)
                CurrentFish = LagoonFish.Small;
            else if (rarityRoll < mediumFishCutoff)
                CurrentFish = LagoonFish.Medium;
            else
                CurrentFish = LagoonFish.Large;

            CatchTimeRemaining = CatchTimeLimit;
            IsWaitingForBite = false;
            IsFishing = true;
        }

        private static float GetProgressDecayPerSecond(LagoonFish fish)
        {
            switch (fish)
            {
                case LagoonFish.Small:
                    return SmallFishDecayPerSecond;
                case LagoonFish.Medium:
                    return MediumFishDecayPerSecond;
                case LagoonFish.Large:
                    return LargeFishDecayPerSecond;
                default:
                    throw new ArgumentOutOfRangeException(nameof(fish));
            }
        }

        private static void ValidateFish(LagoonFish fish)
        {
            if (fish < LagoonFish.Small || fish > LagoonFish.Large)
                throw new ArgumentOutOfRangeException(nameof(fish));
        }

        private static void ValidateUpgrade(LagoonUpgrade upgrade)
        {
            if (upgrade < LagoonUpgrade.Rod || upgrade > LagoonUpgrade.Cargo)
                throw new ArgumentOutOfRangeException(nameof(upgrade));
        }

        private static void ValidateUnitRoll(float roll, string parameterName)
        {
            if (float.IsNaN(roll) || float.IsInfinity(roll) ||
                roll < 0f || roll > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    roll,
                    "Roll must be between 0 and 1, inclusive."
                );
            }
        }

        private static void ValidateDeltaTime(float deltaSeconds)
        {
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) ||
                deltaSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(deltaSeconds),
                    deltaSeconds,
                    "Delta time must be a finite, non-negative number."
                );
            }
        }
    }
}
