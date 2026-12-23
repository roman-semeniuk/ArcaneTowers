using ArcaneTowers.Audio;
using ArcaneTowers.Cards;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers.UI
{
    public class UIManager : MonoBehaviour
    {
        [Header("Systems")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private EnergySystem playerEnergy;
        [SerializeField] private CardSystem playerCards;
        [SerializeField] private CardPlacementController placementController;

        [Header("Left Sidebar")]
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private GameObject doubleEnergyBanner;
        [SerializeField] private TMP_Text playerHpText;
        [SerializeField] private TMP_Text enemyHpText;
        [SerializeField] private TMP_Text difficultyBadgeText;
        [SerializeField] private Button muteButton;
        [SerializeField] private TMP_Text muteButtonText;

        [Header("Right Sidebar")]
        [SerializeField] private Image energyBarFill;
        [SerializeField] private TMP_Text energyText;
        [SerializeField] private CardSlotUI[] cardSlots = new CardSlotUI[4];
        [SerializeField] private Image nextCardIcon;
        [SerializeField] private TMP_Text nextCardNameText;

        [Header("Overlays")]
        [SerializeField] private GameObject startPanel;
        [SerializeField] private Button easyAiButton;
        [SerializeField] private Button smartAiButton;
        [SerializeField] private Button startMatchButton;
        [SerializeField] private TMP_Text selectedDifficultyText;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultStatsText;
        [SerializeField] private Button restartButton;

        private AIDifficulty selectedDifficulty = AIDifficulty.Easy;
        private float hpRefreshTimer;
        private int lastDisplayedEnergy = -1;
        private int lastDisplayedMaxEnergy = -1;

        private void Awake()
        {
            if (easyAiButton != null)
            {
                easyAiButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Easy));
            }

            if (smartAiButton != null)
            {
                smartAiButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Smart));
            }

            if (startMatchButton != null)
            {
                startMatchButton.onClick.AddListener(HandleStartClicked);
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(HandleRestartClicked);
            }

            if (muteButton != null)
            {
                muteButton.onClick.AddListener(HandleMuteClicked);
            }
        }

        private void OnEnable()
        {
            if (gameManager != null)
            {
                gameManager.OnMatchStateChanged += HandleMatchStateChanged;
                gameManager.OnTimerUpdated += HandleTimerUpdated;
                gameManager.OnLastMinuteStarted += HandleLastMinuteStarted;
                gameManager.OnMatchEnded += HandleMatchEnded;
            }

            if (playerEnergy != null)
            {
                playerEnergy.OnEnergyChanged += HandleEnergyChanged;
            }

            if (playerCards != null)
            {
                playerCards.OnHandChanged += RefreshHandUI;
            }

            if (placementController != null)
            {
                placementController.OnSlotSelectionChanged += HandleSlotSelectionChanged;
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnMatchStateChanged -= HandleMatchStateChanged;
                gameManager.OnTimerUpdated -= HandleTimerUpdated;
                gameManager.OnLastMinuteStarted -= HandleLastMinuteStarted;
                gameManager.OnMatchEnded -= HandleMatchEnded;
            }

            if (playerEnergy != null)
            {
                playerEnergy.OnEnergyChanged -= HandleEnergyChanged;
            }

            if (playerCards != null)
            {
                playerCards.OnHandChanged -= RefreshHandUI;
            }

            if (placementController != null)
            {
                placementController.OnSlotSelectionChanged -= HandleSlotSelectionChanged;
            }
        }

        private void Start()
        {
            SelectDifficulty(AIDifficulty.Easy);
            if (doubleEnergyBanner != null) doubleEnergyBanner.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (startPanel != null) startPanel.SetActive(true);
            RefreshTowerHPTexts();
            RefreshMuteButtonText();
        }

        private void Update()
        {
            if (gameManager == null || gameManager.State != MatchState.Playing)
            {
                return;
            }

            hpRefreshTimer -= Time.deltaTime;
            if (hpRefreshTimer <= 0f)
            {
                hpRefreshTimer = 0.25f;
                RefreshTowerHPTexts();
            }
        }

        private void SelectDifficulty(AIDifficulty diff)
        {
            selectedDifficulty = diff;
            string label = diff == AIDifficulty.Easy ? "Easy AI" : "Smart AI";

            if (selectedDifficultyText != null)
            {
                selectedDifficultyText.text = $"Складність: {label}";
            }

            if (difficultyBadgeText != null)
            {
                difficultyBadgeText.text = $"ШІ: {label}";
            }
        }

        private void HandleStartClicked()
        {
            if (startPanel != null) startPanel.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (doubleEnergyBanner != null) doubleEnergyBanner.SetActive(false);

            if (gameManager != null)
            {
                gameManager.StartMatch(selectedDifficulty);
            }

            RefreshHandUI();
            RefreshTowerHPTexts();
        }

        private void HandleRestartClicked()
        {
            if (gameManager != null)
            {
                gameManager.RestartGame();
            }
        }

        private void HandleMuteClicked()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.ToggleMute();
            }

            RefreshMuteButtonText();
        }

        private void RefreshMuteButtonText()
        {
            if (muteButtonText == null)
            {
                return;
            }

            bool muted = AudioManager.Instance != null && AudioManager.Instance.IsMuted;
            muteButtonText.text = muted ? "Звук: ВИМК" : "Звук: УВІМК";
        }

        private void HandleMatchStateChanged(MatchState state)
        {
            if (startPanel != null)
            {
                startPanel.SetActive(state == MatchState.WaitingToStart);
            }
        }

        private void HandleTimerUpdated(float remainingSeconds)
        {
            if (timerText == null)
            {
                return;
            }

            int totalSeconds = Mathf.CeilToInt(remainingSeconds);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = $"{minutes:00}:{seconds:00}";
        }

        private void HandleLastMinuteStarted()
        {
            if (doubleEnergyBanner != null)
            {
                doubleEnergyBanner.SetActive(true);
            }
        }

        private void HandleEnergyChanged(float current, float max)
        {
            if (energyBarFill != null && max > 0f)
            {
                energyBarFill.fillAmount = Mathf.Clamp01(current / max);
            }

            int currentInt = Mathf.FloorToInt(current);
            int maxInt = Mathf.RoundToInt(max);
            if (currentInt == lastDisplayedEnergy && maxInt == lastDisplayedMaxEnergy)
            {
                return;
            }

            lastDisplayedEnergy = currentInt;
            lastDisplayedMaxEnergy = maxInt;

            if (energyText != null)
            {
                energyText.text = $"{currentInt} / {maxInt}";
            }

            RefreshSlotAffordability();
        }

        private void HandleSlotSelectionChanged(int selectedSlot)
        {
            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].SetSelected(i == selectedSlot);
                }
            }
        }

        private void RefreshHandUI()
        {
            if (playerCards == null)
            {
                return;
            }

            int selected = placementController != null ? placementController.SelectedSlot : -1;
            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] == null)
                {
                    continue;
                }

                CardData card = playerCards.GetCardInSlot(i);
                bool affordable = card != null && playerEnergy != null && playerEnergy.CanAfford(card.energyCost);
                cardSlots[i].SetCard(card, affordable, i == selected);
            }

            CardData nextCard = playerCards.PeekNextCard();
            if (nextCardIcon != null)
            {
                bool hasNextIcon = nextCard != null && nextCard.icon != null;
                nextCardIcon.enabled = hasNextIcon;
                nextCardIcon.sprite = hasNextIcon ? nextCard.icon : null;
                if (hasNextIcon)
                {
                    nextCardIcon.color = Color.white;
                }
            }

            if (nextCardNameText != null)
            {
                nextCardNameText.text = nextCard != null ? $"{nextCard.cardName} ({nextCard.energyCost})" : "-";
            }
        }

        private void RefreshSlotAffordability()
        {
            if (playerCards == null || playerEnergy == null)
            {
                return;
            }

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] == null)
                {
                    continue;
                }

                CardData card = playerCards.GetCardInSlot(i);
                bool affordable = card != null && playerEnergy.CanAfford(card.energyCost);
                cardSlots[i].SetAffordable(affordable);
            }
        }

        private void RefreshTowerHPTexts()
        {
            if (gameManager == null)
            {
                return;
            }

            if (playerHpText != null)
            {
                playerHpText.text = $"Сині HP: {Mathf.CeilToInt(gameManager.GetTeamTotalHP(Team.Player))}";
            }

            if (enemyHpText != null)
            {
                enemyHpText.text = $"Червоні HP: {Mathf.CeilToInt(gameManager.GetTeamTotalHP(Team.Enemy))}";
            }
        }

        private void HandleMatchEnded(MatchResult result)
        {
            RefreshTowerHPTexts();

            if (resultPanel == null)
            {
                return;
            }

            resultPanel.SetActive(true);

            if (resultTitleText != null)
            {
                resultTitleText.text = result switch
                {
                    MatchResult.Victory => "ПЕРЕМОГА!",
                    MatchResult.Defeat => "ПОРАЗКА",
                    _ => "НІЧИЯ"
                };
            }

            if (resultStatsText != null && gameManager != null)
            {
                MatchStats s = gameManager.Stats;
                resultStatsText.text =
                    $"Зіграно карт: {s.PlayerCardsPlayed} vs {s.EnemyCardsPlayed}\n" +
                    $"Витрачено енергії: {s.PlayerEnergySpent} vs {s.EnemyEnergySpent}\n" +
                    $"Знищено башт: {s.PlayerTowersDestroyed} vs {s.EnemyTowersDestroyed}\n" +
                    $"Шкода по спорудах: {Mathf.RoundToInt(s.PlayerBuildingDamage)} vs {Mathf.RoundToInt(s.EnemyBuildingDamage)}";
            }
        }
    }
}
