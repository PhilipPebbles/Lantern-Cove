using System;
using UnityEngine;
using UnityEngine.UI;

namespace LagoonFishing
{
    [DisallowMultipleComponent]
    public sealed class LagoonFishingHud : MonoBehaviour
    {
        private static readonly Color SeaFoam =
            new Color32(181, 239, 224, 255);
        private static readonly Color WarmGold =
            new Color32(255, 196, 92, 255);

        [Header("Run Status")]
        [SerializeField] private Text moneyText;
        [SerializeField] private Text cargoText;
        [SerializeField] private Text fishSummaryText;

        [Header("Prompt and Feedback")]
        [SerializeField] private GameObject promptPanel;
        [SerializeField] private Text promptText;
        [SerializeField] private GameObject feedbackPanel;
        [SerializeField] private Text feedbackText;

        [Header("Catch")]
        [SerializeField] private GameObject catchPanel;
        [SerializeField] private Text catchFishText;
        [SerializeField] private Text catchTimeText;
        [SerializeField] private Image catchProgressFill;

        [Header("Dock Shop")]
        [SerializeField] private GameObject shopScrim;
        [SerializeField] private Text shopMoneyText;
        [SerializeField] private Text shopFeedbackText;
        [SerializeField] private Text smallFishText;
        [SerializeField] private Text mediumFishText;
        [SerializeField] private Text largeFishText;
        [SerializeField] private Text sellButtonText;
        [SerializeField] private Button sellButton;
        [SerializeField] private Button rodButton;
        [SerializeField] private Button speedButton;
        [SerializeField] private Button cargoButton;
        [SerializeField] private Text rodButtonText;
        [SerializeField] private Text speedButtonText;
        [SerializeField] private Text cargoButtonText;
        [SerializeField] private Button leaveButton;

        [Header("Victory")]
        [SerializeField] private GameObject victoryScrim;
        [SerializeField] private Text victorySummaryText;
        [SerializeField] private Button replayButton;
        [SerializeField] private Button menuButton;

        private Action sell;
        private Action<LagoonUpgrade> buy;
        private Action leaveDock;
        private Action replay;
        private Action menu;
        private bool listenersAttached;
        private LagoonRun renderedRun;
        private int renderedEconomyVersion;
        private int displayedCatchTenths = -1;
        private float displayedCatchProgress = -1f;

        internal bool HasTransactionSound(Button button) =>
            button == sellButton || button == rodButton || button == speedButton || button == cargoButton;

        private void Awake()
        {
            if (catchPanel != null)
                catchPanel.SetActive(false);

            if (promptPanel != null)
                promptPanel.SetActive(false);

            if (feedbackPanel != null)
                feedbackPanel.SetActive(false);

            if (shopScrim != null)
                shopScrim.SetActive(false);

            if (victoryScrim != null)
                victoryScrim.SetActive(false);
        }

        /// <summary>
        /// Connects the prefab view to the current gameplay session. Runtime
        /// listeners are installed once; subsequent valid calls only replace
        /// the callback targets and cannot stack button invocations.
        /// </summary>
        public bool Bind(
            Action sell,
            Action<LagoonUpgrade> buy,
            Action leaveDock,
            Action replay,
            Action menu)
        {
            if (!HasRequiredReferences())
            {
                Debug.LogError(
                    "LagoonFishingHud has missing prefab references. " +
                    "Assign every serialized HUD field before binding.",
                    this
                );
                return false;
            }

            if (sell == null || buy == null || leaveDock == null ||
                replay == null || menu == null)
            {
                Debug.LogError(
                    "LagoonFishingHud requires non-null gameplay callbacks.",
                    this
                );
                return false;
            }

            this.sell = sell;
            this.buy = buy;
            this.leaveDock = leaveDock;
            this.replay = replay;
            this.menu = menu;

            if (!listenersAttached)
            {
                sellButton.onClick.AddListener(HandleSell);
                rodButton.onClick.AddListener(HandleBuyRod);
                speedButton.onClick.AddListener(HandleBuySpeed);
                cargoButton.onClick.AddListener(HandleBuyCargo);
                leaveButton.onClick.AddListener(HandleLeaveDock);
                replayButton.onClick.AddListener(HandleReplay);
                menuButton.onClick.AddListener(HandleMenu);
                listenersAttached = true;
            }

            return true;
        }

        public void Render(
            LagoonRun run,
            string prompt,
            string feedback,
            bool shopOpen)
        {
            bool economyChanged = renderedRun != run || renderedEconomyVersion != run.EconomyVersion;
            if (economyChanged)
            {
                moneyText.text = $"${run.Money}";
                cargoText.text = $"CARGO  {run.CargoUsed} / {run.CargoCapacity}";
                cargoText.color = run.CargoUsed >= run.CargoCapacity ? WarmGold : SeaFoam;
                fishSummaryText.text =
                    $"SMALL {run.GetFishCount(LagoonFish.Small)}   MEDIUM {run.GetFishCount(LagoonFish.Medium)}   LARGE {run.GetFishCount(LagoonFish.Large)}";
                renderedRun = run;
                renderedEconomyVersion = run.EconomyVersion;
            }

            // The live catch, a recent result, and a sailing prompt are mutually exclusive.
            bool showSailingHud = !run.IsComplete && !shopOpen;
            bool showCatch = showSailingHud && run.IsFishing;
            bool showFeedback = showSailingHud && !showCatch && !string.IsNullOrWhiteSpace(feedback);
            bool showPrompt = showSailingHud && !showCatch && !showFeedback && !string.IsNullOrWhiteSpace(prompt);
            SetVisible(feedbackPanel, showFeedback);
            SetVisible(promptPanel, showPrompt);
            if (showFeedback)
                SetText(feedbackText, feedback);
            if (showPrompt)
                SetText(promptText, prompt);
            bool startedCatch = showCatch && !catchPanel.activeSelf;
            SetVisible(catchPanel, showCatch);
            if (showCatch)
                UpdateCatch(run, startedCatch);

            bool showShop = shopOpen && !run.IsComplete;
            bool refreshShop = showShop && (!shopScrim.activeSelf || economyChanged);
            SetVisible(shopScrim, showShop);
            if (refreshShop)
                RefreshShop(run);
            if (showShop)
                SetText(shopFeedbackText, string.IsNullOrWhiteSpace(feedback) ? "Sell your catch and upgrade the boat." : feedback);

            if (run.IsComplete && (!victoryScrim.activeSelf || economyChanged))
            {
                victorySummaryText.text =
                    $"{feedback}\n" +
                    $"FINAL BANK  ${run.Money}    CARGO  {run.CargoUsed} / {run.CargoCapacity}";
            }
            SetVisible(victoryScrim, run.IsComplete);
        }

        private void UpdateCatch(LagoonRun run, bool startedCatch)
        {
            if (startedCatch)
                catchFishText.text = $"REELING IN: {GetFishName(run.CurrentFish)}";

            int tenths = Mathf.CeilToInt(run.CatchTimeRemaining * 10f);
            if (startedCatch || displayedCatchTenths != tenths)
            {
                displayedCatchTenths = tenths;
                catchTimeText.text = $"{tenths * .1f:0.0}s";
            }

            float progress = run.CatchProgress;
            if (startedCatch || displayedCatchProgress != progress)
            {
                displayedCatchProgress = progress;
                catchProgressFill.rectTransform.anchorMax = new Vector2(progress, 1f);
                catchProgressFill.color = Color.Lerp(SeaFoam, WarmGold, progress);
            }
        }

        private void RefreshShop(LagoonRun run)
        {
            shopMoneyText.text = $"MONEY  ${run.Money}     CARGO  {run.CargoUsed} / {run.CargoCapacity}";
            int totalValue = UpdateFishSaleRow(run, LagoonFish.Small, "SMALL FISH", smallFishText)
                + UpdateFishSaleRow(run, LagoonFish.Medium, "MEDIUM FISH", mediumFishText)
                + UpdateFishSaleRow(run, LagoonFish.Large, "LARGE FISH", largeFishText);
            sellButton.interactable = totalValue > 0;
            sellButtonText.text = totalValue > 0 ? $"SELL ALL  +${totalValue}" : "NO FISH TO SELL";
            UpdateUpgradeButton(run, LagoonUpgrade.Rod, rodButton, rodButtonText);
            UpdateUpgradeButton(run, LagoonUpgrade.Speed, speedButton, speedButtonText);
            UpdateUpgradeButton(run, LagoonUpgrade.Cargo, cargoButton, cargoButtonText);
        }

        private static int UpdateFishSaleRow(LagoonRun run, LagoonFish fish, string title, Text label)
        {
            int count = run.GetFishCount(fish);
            int price = LagoonRun.GetFishValue(fish);
            int value = count * price;
            label.text = $"{title}     {count} x ${price}     ${value}";
            return value;
        }

        private static void SetVisible(GameObject panel, bool visible)
        {
            if (panel.activeSelf != visible)
                panel.SetActive(visible);
        }

        private static void SetText(Text label, string text)
        {
            if (label.text != text)
                label.text = text;
        }

        private void OnDestroy()
        {
            if (!listenersAttached)
                return;

            if (sellButton != null)
                sellButton.onClick.RemoveListener(HandleSell);
            if (rodButton != null)
                rodButton.onClick.RemoveListener(HandleBuyRod);
            if (speedButton != null)
                speedButton.onClick.RemoveListener(HandleBuySpeed);
            if (cargoButton != null)
                cargoButton.onClick.RemoveListener(HandleBuyCargo);
            if (leaveButton != null)
                leaveButton.onClick.RemoveListener(HandleLeaveDock);
            if (replayButton != null)
                replayButton.onClick.RemoveListener(HandleReplay);
            if (menuButton != null)
                menuButton.onClick.RemoveListener(HandleMenu);
        }

        private bool HasRequiredReferences()
        {
            return moneyText != null &&
                cargoText != null &&
                fishSummaryText != null &&
                promptPanel != null &&
                promptText != null &&
                feedbackPanel != null &&
                feedbackText != null &&
                catchPanel != null &&
                catchFishText != null &&
                catchTimeText != null &&
                catchProgressFill != null &&
                shopScrim != null &&
                shopMoneyText != null &&
                shopFeedbackText != null &&
                smallFishText != null &&
                mediumFishText != null &&
                largeFishText != null &&
                sellButtonText != null &&
                sellButton != null &&
                rodButton != null &&
                speedButton != null &&
                cargoButton != null &&
                rodButtonText != null &&
                speedButtonText != null &&
                cargoButtonText != null &&
                leaveButton != null &&
                victoryScrim != null &&
                victorySummaryText != null &&
                replayButton != null &&
                menuButton != null;
        }

        private void HandleSell()
        {
            sell?.Invoke();
        }

        private void HandleBuyRod()
        {
            buy?.Invoke(LagoonUpgrade.Rod);
        }

        private void HandleBuySpeed()
        {
            buy?.Invoke(LagoonUpgrade.Speed);
        }

        private void HandleBuyCargo()
        {
            buy?.Invoke(LagoonUpgrade.Cargo);
        }

        private void HandleLeaveDock()
        {
            leaveDock?.Invoke();
        }

        private void HandleReplay()
        {
            replay?.Invoke();
        }

        private void HandleMenu()
        {
            menu?.Invoke();
        }

        private static void UpdateUpgradeButton(
            LagoonRun run,
            LagoonUpgrade upgrade,
            Button button,
            Text label)
        {
            int level = run.GetUpgradeLevel(upgrade);
            string heading = $"{GetUpgradeName(upgrade).ToUpperInvariant()}\n" +
                $"<size=18>Level {level} / {LagoonRun.MaxUpgradeLevel}</size>";

            if (level == LagoonRun.MaxUpgradeLevel)
            {
                button.interactable = false;
                label.text = $"{heading}\n<size=18>{GetUpgradeBenefit(upgrade, level)}</size>\n" +
                    "<color=#B5EFE0>MAX LEVEL</color>";
                return;
            }

            int nextLevel = level + 1;
            int price = LagoonRun.GetUpgradePrice(upgrade, nextLevel);
            int shortfall = price - run.Money;
            button.interactable = shortfall <= 0;
            string status = shortfall > 0
                ? $"<color=#FFC45C>${price}  |  Need ${shortfall} more</color>"
                : $"<color=#B5EFE0>BUY ${price}</color>";
            label.text = $"{heading}\n<size=17>Next: {GetUpgradeBenefit(upgrade, nextLevel)}</size>\n{status}";
        }

        internal static string GetUpgradeName(LagoonUpgrade upgrade) => upgrade switch
        {
            LagoonUpgrade.Rod => "Fishing Rod",
            LagoonUpgrade.Speed => "Boat Speed",
            LagoonUpgrade.Cargo => "Cargo Capacity",
            _ => throw new ArgumentOutOfRangeException(nameof(upgrade))
        };

        private static string GetUpgradeBenefit(LagoonUpgrade upgrade, int level)
        {
            switch (upgrade)
            {
                case LagoonUpgrade.Rod:
                    if (level == LagoonRun.GetRequiredRodLevel(LagoonHotspotTier.Offshore))
                        return "Unlocks Offshore";
                    if (level == LagoonRun.GetRequiredRodLevel(LagoonHotspotTier.Deep))
                        return "Unlocks Deep";
                    return $"Power {LagoonRun.GetRodUnitsPerPress(level)} / Faster bites";
                case LagoonUpgrade.Speed:
                    int boost = Mathf.RoundToInt((LagoonRun.GetSpeedMultiplier(level) - 1f) * 100f);
                    return $"+{boost}% base speed";
                case LagoonUpgrade.Cargo:
                    return $"{LagoonRun.GetCargoCapacity(level)} fish slots";
                default:
                    throw new ArgumentOutOfRangeException(nameof(upgrade));
            }
        }

        private static string GetFishName(LagoonFish fish)
        {
            switch (fish)
            {
                case LagoonFish.Small:
                    return "SMALL FISH";
                case LagoonFish.Medium:
                    return "MEDIUM FISH";
                case LagoonFish.Large:
                    return "LARGE FISH";
                default:
                    return "FISH";
            }
        }
    }
}
