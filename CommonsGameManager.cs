using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using TMPro;

/// <summary>
/// Central game controller for the Commons simulation.
/// It holds the core game state, coordinates UI updates, resolves turns,
/// manages tutorial flow, truce logic, logging, and final results.
/// </summary>
public class CommonsGameManager : MonoBehaviour
{
    [Header("UI")]
    // Main text fields used to separate player, AI, and shared system feedback.
    public TMP_Text playerLogText;
    public TMP_Text aiLogText;
    public TMP_Text systemLogText;
    public TMP_Text playerStatsText;
    public TMP_Text aiStatsText;
    public TMP_Text pastureStatsText;
    public TMP_Text turnText;
    public TMP_Text pendingActionText;
    public TMP_Text sheepSelectionText;
    public TMP_Text repairValueText;
    public TMP_Text buildSelectionText;
    public GameObject buildOptionsPanel;
    public GameObject trucePanel;
    public GameObject truceButton;
    public TMP_Text truceSheepValueText;
    public TMP_Text truceRepairValueText;
    public TMP_Text truceTurnIntervalValueText;
    public TMP_Text truceStatusText;
    public GameObject gameOverPanel;
    public TMP_Text gameOverTitleText;
    public TMP_Text gameOverResultsText;

    [Header("Tutorial UI")]
    // Tutorial references are kept separate so the game can hide normal play
    // until the player has stepped through the introduction.
    public GameObject tutorialPanel;
    public TMP_Text tutorialTitleText;
    public TMP_Text tutorialBodyText;
    public GameObject tutorialBackButton;
    public GameObject tutorialNextButton;
    public GameObject tutorialStartButton;
    public GameObject gameplayUIRoot;

    // Tracks which tutorial page is currently visible.
    private int tutorialPage = 0;

    // Titles and bodies are stored as parallel arrays so the page index can
    // drive both pieces of tutorial content together.
    private string[] tutorialTitles =
    {
        "Welcome",
        "Your Goal",
        "Actions",
        "Important Rule",
        "Prices of Buildings",
        "Winning"
    };

    private string[] tutorialBodies =
    {
        "Welcome to the Commons Game. You and the AI share one pasture.",
        "Your goal is to grow your village while keeping the shared pasture healthy.",
        "Each turn, you can choose whether to buy or sell sheep, repair the pasture, and build a structure.",
        "More sheep can earn more coins, but too many sheep will eat too much grass and damage the pasture.",
        "Cost, Score and Maintanence of each building; Library: 10,5,2. Garden: 4,2,1. Fountain: 6,3,1. Statue: 8,4,2.",
        "At the end, the winner is the home with the best village score. But if the pasture collapses, the commons fails."
    };


    [Header("Optional World View")]
    // Optional 3D/scene representation that mirrors the data shown in the UI.
    public SimpleWorldView worldView;

    [Header("Game Settings")]
    // Tunable values that define the economy and loss conditions of the game.
    public int sheepCost = 3;
    public int coinsPerSheep = 1;
    public float repairRate = 0.05f;
    public int maxTurns = 20;
    public float lossHealthThreshold = 0.15f;

    // Master lookup for structure rules such as cost, score, and upkeep.
    private Dictionary<string, BuildingData> buildings;

    // The two competing homes and the shared resource they depend on.
    private Home playerHome;
    private Home aiHome;
    private Pasture pasture;

    // Basic run-state flags.
    private int turn = 1;
    private bool gameOver = false;

    // Separate log channels keep the interface readable instead of mixing all
    // events into one long message stream.
    private readonly List<string> playerLogMessages = new List<string>();
    private readonly List<string> aiLogMessages = new List<string>();
    private readonly List<string> systemLogMessages = new List<string>();
    private readonly List<string> csvLogLines = new List<string>();
    private string csvLogFilePath;

    // Truce state is stored here so it can be checked by both the UI and the
    // turn-resolution logic.
    private bool truceActive = false;
    private bool truceBroken = false;
    private bool truceProposed = false;
    private int truceAllowedSheep = 0;
    private int truceRequiredRepair = 0;
    private int truceTurnInterval = 1;
    private int truceAcceptedTurn = -1;
    private int playerLastTruceBuyTurn = -1;

    // The player's choice is collected through UI buttons, then applied only
    // when End Turn is pressed.
    private PlayerAction pendingPlayerAction = new PlayerAction();

    /// <summary>
    /// Defines the numerical properties of a building type.
    /// </summary>
    [Serializable]
    public class BuildingData
    {
        public int cost;
        public int score;
        public int maintenance;

        public BuildingData(int cost, int score, int maintenance)
        {
            this.cost = cost;
            this.score = score;
            this.maintenance = maintenance;
        }
    }

    /// <summary>
    /// Represents one settlement in the game, including its sheep, coins,
    /// and any structures it has built.
    /// </summary>
    [Serializable]
    public class Home
    {
        public string name;
        public int sheep;
        public int coins;
        public List<string> buildings = new List<string>();

        public Home(string name, int sheep, int coins)
        {
            this.name = name;
            this.sheep = sheep;
            this.coins = coins;
        }

        /// <summary>
        /// Buys or sells sheep depending on the sign of <paramref name="amount"/>.
        /// Positive values attempt to buy; negative values attempt to sell.
        /// </summary>
        public (int bought, int sold) BuySheep(int amount, int sheepCost)
        {
            // Round to ensure the action stays in whole sheep even if another
            // caller ever passes a non-integer value.
            amount = Mathf.RoundToInt(amount);
            int bought = 0;
            int sold = 0;

            if (amount > 0)
            {
                // A home can never buy more sheep than it can afford.
                int affordable = Mathf.Min(amount, coins / sheepCost);
                sheep += affordable;
                coins -= affordable * sheepCost;
                bought = affordable;
            }
            else if (amount < 0)
            {
                // Likewise, it cannot sell sheep it does not own.
                sold = Mathf.Min(-amount, sheep);
                sheep -= sold;
                coins += sold * sheepCost;
            }

            return (bought, sold);
        }

        /// <summary>
        /// Grants income based on the current number of sheep.
        /// </summary>
        public int EarnIncome(int coinsPerSheep)
        {
            int earned = sheep * coinsPerSheep;
            coins += earned;
            return earned;
        }

        /// <summary>
        /// Spends coins to restore pasture health.
        /// </summary>
        public int RepairPasture(Pasture pasture, int amount, float repairRate)
        {
            // Repair cannot be negative, and spending is capped by available coins.
            amount = Mathf.Max(0, amount);
            int spent = Mathf.Min(amount, coins);
            coins -= spent;
            pasture.health = Mathf.Min(1f, pasture.health + spent * repairRate);
            return spent;
        }

        /// <summary>
        /// Attempts to build a named structure if it exists, is not already owned,
        /// and the home can pay for it.
        /// </summary>
        public bool BuildStructure(string buildingName, Dictionary<string, BuildingData> buildingDefs)
        {
            if (string.IsNullOrEmpty(buildingName))
                return false;

            // Normalising to lower case allows UI input to be forgiving while the
            // internal dictionary stays consistent.
            buildingName = buildingName.ToLower();

            if (!buildingDefs.ContainsKey(buildingName))
                return false;

            if (buildings.Contains(buildingName))
                return false;

            int cost = buildingDefs[buildingName].cost;
            if (coins >= cost)
            {
                coins -= cost;
                buildings.Add(buildingName);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Calculates the total village score from all currently owned buildings.
        /// </summary>
        public int VillageScore(Dictionary<string, BuildingData> buildingDefs)
        {
            int total = 0;
            foreach (string b in buildings)
            {
                if (buildingDefs.ContainsKey(b))
                    total += buildingDefs[b].score;
            }
            return total;
        }

        /// <summary>
        /// Calculates the total maintenance cost due this turn.
        /// </summary>
        public int TotalUpkeep(Dictionary<string, BuildingData> buildingDefs)
        {
            int total = 0;
            foreach (string b in buildings)
            {
                if (buildingDefs.ContainsKey(b))
                    total += buildingDefs[b].maintenance;
            }
            return total;
        }

        /// <summary>
        /// Pays building upkeep. If the home cannot afford full maintenance,
        /// it removes the most expensive buildings first until the remaining
        /// upkeep becomes payable.
        /// </summary>
        public (int paid, List<string> removed) PayMaintenance(Dictionary<string, BuildingData> buildingDefs)
        {
            List<string> removed = new List<string>();

            if (buildings.Count == 0)
                return (0, removed);

            int totalCost = TotalUpkeep(buildingDefs);

            if (coins >= totalCost)
            {
                coins -= totalCost;
                return (totalCost, removed);
            }

            // Higher-maintenance buildings are removed first because they place
            // the greatest strain on the settlement's economy.
            List<string> sortedBuildings = buildings
                .OrderByDescending(b => buildingDefs[b].maintenance)
                .ToList();

            foreach (string b in sortedBuildings)
            {
                if (coins >= totalCost)
                    break;

                buildings.Remove(b);
                removed.Add(b);
                totalCost -= buildingDefs[b].maintenance;
            }

            int paid = Mathf.Min(coins, totalCost);
            coins -= paid;

            return (paid, removed);
        }

        /// <summary>
        /// Returns a readable list of owned buildings for UI and results screens.
        /// </summary>
        public string BuildingSummary()
        {
            return buildings.Count == 0 ? "none" : string.Join(", ", buildings);
        }
    }

    /// <summary>
    /// Stores the state of the shared pasture and handles ecological changes
    /// such as regrowth, recovery, damage, and feeding.
    /// </summary>
    [Serializable]
    public class Pasture
    {
        public float grass;
        public float maxGrass;
        public float regrow;
        public float eatPerSheep;
        public float health;
        public float damageRate;
        public float recoveryRate;

        public Pasture(float grass, float maxGrass, float regrow, float eatPerSheep, float health, float damageRate, float recoveryRate)
        {
            this.grass = grass;
            this.maxGrass = maxGrass;
            this.regrow = regrow;
            this.eatPerSheep = eatPerSheep;
            this.health = health;
            this.damageRate = damageRate;
            this.recoveryRate = recoveryRate;
        }

        /// <summary>
        /// Regrows grass. Health scales the amount of regrowth, so a damaged
        /// pasture becomes less productive over time.
        /// </summary>
        public float Grow()
        {
            float growth = regrow * health;
            grass = Mathf.Min(maxGrass, grass + growth);
            return growth;
        }

        /// <summary>
        /// Allows the pasture to heal gradually each turn.
        /// </summary>
        public float Recover()
        {
            float oldHealth = health;
            health = Mathf.Min(1f, health + recoveryRate);
            return health - oldHealth;
        }

        /// <summary>
        /// Applies environmental damage, usually after overgrazing.
        /// </summary>
        public float Damage()
        {
            float oldHealth = health;
            health = Mathf.Max(0f, health - damageRate);
            return oldHealth - health;
        }

        /// <summary>
        /// Feeds all homes from the same shared grass supply.
        /// If there is not enough grass, the pasture is damaged and sheep numbers
        /// are reduced proportionally.
        /// </summary>
        public FeedResult FeedHomes(List<Home> homes)
        {
            int totalSheep = homes.Sum(h => h.sheep);
            float demand = totalSheep * eatPerSheep;

            float startingGrass = grass;
            List<int> startingSheep = homes.Select(h => h.sheep).ToList();

            float eaten = Mathf.Min(startingGrass, demand);
            grass -= eaten;

            bool damaged = false;
            if (demand > startingGrass)
            {
                // Demand beyond supply represents overgrazing pressure.
                Damage();
                damaged = true;
            }

            int sheepDied = 0;
            if (demand > 0f && eaten < demand)
            {
                // Sheep survival is scaled by the share of food that was
                // actually available, rather than removing them arbitrarily.
                float fedFraction = eaten / demand;

                foreach (Home home in homes)
                    home.sheep = Mathf.FloorToInt(home.sheep * fedFraction);

                for (int i = 0; i < homes.Count; i++)
                    sheepDied += startingSheep[i] - homes[i].sheep;
            }

            return new FeedResult
            {
                totalSheep = totalSheep,
                demand = demand,
                eaten = eaten,
                damaged = damaged,
                sheepDied = sheepDied
            };
        }
    }

    /// <summary>
    /// Simple data carrier describing what happened when sheep attempted to feed.
    /// </summary>
    public class FeedResult
    {
        public int totalSheep;
        public float demand;
        public float eaten;
        public bool damaged;
        public int sheepDied;
    }

    /// <summary>
    /// Stores a single turn decision: sheep transaction, repair spend, and build choice.
    /// </summary>
    [Serializable]
    public class PlayerAction
    {
        public int sheep = 0;
        public int repair = 0;
        public string build = null;

        /// <summary>
        /// Clears the action back to a neutral "do nothing" state.
        /// </summary>
        public void Reset()
        {
            sheep = 0;
            repair = 0;
            build = null;
        }

        /// <summary>
        /// Converts the selected action into readable text for the UI and logs.
        /// </summary>
        public string Summary()
        {
            List<string> parts = new List<string>();

            if (sheep > 0) parts.Add($"Buy {sheep} sheep");
            else if (sheep < 0) parts.Add($"Sell {-sheep} sheep");

            if (repair > 0) parts.Add($"Repair {repair}");
            if (!string.IsNullOrEmpty(build)) parts.Add($"Build {build}");

            return parts.Count == 0 ? "No action selected" : string.Join(" | ", parts);
         }
    }

    /// <summary>
    /// Used when a message should be routed explicitly rather than inferred.
    /// </summary>
    private enum LogChannel
    {
        Player,
        AI,
        System
    }

    /// <summary>
    /// Initialises the building definitions once when the object wakes.
    /// </summary>
    private void Awake()
    {
        buildings = new Dictionary<string, BuildingData>
        {
            { "garden", new BuildingData(4, 2, 1) },
            { "fountain", new BuildingData(6, 3, 1) },
            { "statue", new BuildingData(8, 4, 2) },
            { "library", new BuildingData(10, 5, 2) }
        };
    }

    /// <summary>
    /// Starts a fresh game state as soon as the scene begins.
    /// </summary>
    private void Start()
    {
        ResetGame();
    }

    /// <summary>
    /// Restores all gameplay values, UI panels, logs, and tutorial state to
    /// their starting conditions.
    /// </summary>
    public void ResetGame()
    {
        playerHome = new Home("Player", 5, 10);
        aiHome = new Home("AI Home", 5, 10);

        pasture = new Pasture(
            grass: 30,
            maxGrass: 40,
            regrow: 6,
            eatPerSheep: 1,
            health: 1f,
            damageRate: 0.08f,
            recoveryRate: 0.02f
        );

        turn = 1;
        gameOver = false;
        truceActive = false;
        truceBroken = false;
        truceProposed = false;
        truceAllowedSheep = 0;
        truceRequiredRepair = 0;
        truceTurnInterval = 1;
        truceAcceptedTurn = -1;
        playerLastTruceBuyTurn = -1;
        pendingPlayerAction.Reset();
        CloseBuildMenu();
        CloseTrucePanel();
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);
        if (gameplayUIRoot != null)
            gameplayUIRoot.SetActive(false);

        InitializeCsvLog();
        ClearLog();
        AddLog("Game ready.");
        FlushTurnLog();

        // The tutorial is shown on reset so each run begins with the same entry point.
        ShowTutorial();
        RefreshUI();
    }

    // These button handlers only update the pending choice. The turn is not
    // resolved until End Turn is pressed.
    public void SelectBuySheep() { if (!gameOver) { pendingPlayerAction.sheep = pendingPlayerAction.sheep == 1 ? 0 : 1; RefreshUI(); } }
    public void SelectSellSheep() { if (!gameOver) { pendingPlayerAction.sheep = pendingPlayerAction.sheep == -1 ? 0 : -1; RefreshUI(); } }
    public void SelectNoSheepChange() { if (!gameOver) { pendingPlayerAction.sheep = 0; RefreshUI(); } }

    public void IncreaseRepair() { if (!gameOver) { pendingPlayerAction.repair = Mathf.Min(2, pendingPlayerAction.repair + 1); RefreshUI(); } }
    public void DecreaseRepair() { if (!gameOver) { pendingPlayerAction.repair = Mathf.Max(0, pendingPlayerAction.repair - 1); RefreshUI(); } }
    public void SelectRepair1() { if (!gameOver) { pendingPlayerAction.repair = 1; RefreshUI(); } }
    public void SelectRepair2() { if (!gameOver) { pendingPlayerAction.repair = 2; RefreshUI(); } }

    public void ClearBuildSelection() { if (!gameOver) { pendingPlayerAction.build = null; RefreshUI(); } }
    public void OpenBuildMenu() { if (buildOptionsPanel != null) buildOptionsPanel.SetActive(true); }
    public void CloseBuildMenu() { if (buildOptionsPanel != null) buildOptionsPanel.SetActive(false); }
    public void SelectBuildGarden() { if (!gameOver) { pendingPlayerAction.build = "garden"; CloseBuildMenu(); RefreshUI(); } }
    public void SelectBuildFountain() { if (!gameOver) { pendingPlayerAction.build = "fountain"; CloseBuildMenu(); RefreshUI(); } }
    public void SelectBuildStatue() { if (!gameOver) { pendingPlayerAction.build = "statue"; CloseBuildMenu(); RefreshUI(); } }
    public void SelectBuildLibrary() { if (!gameOver) { pendingPlayerAction.build = "library"; CloseBuildMenu(); RefreshUI(); } }

    /// <summary>
    /// Opens the truce setup panel if proposals are currently allowed.
    /// </summary>
    public void OpenTrucePanel()
    {
        if (!IsTruceUIAvailable())
            return;

        // The main gameplay panel is hidden to avoid overlapping UI.
        if (gameplayUIRoot != null)
            gameplayUIRoot.SetActive(false);

        if (trucePanel != null)
            trucePanel.SetActive(true);
    }

    /// <summary>
    /// Closes the truce panel and restores gameplay UI when appropriate.
    /// </summary>
    public void CloseTrucePanel()
    {
        if (trucePanel != null)
            trucePanel.SetActive(false);

        bool shouldShowGameplay =
            tutorialPanel != null && !tutorialPanel.activeSelf &&
            gameOverPanel != null && !gameOverPanel.activeSelf;

        if (shouldShowGameplay && gameplayUIRoot != null)
            gameplayUIRoot.SetActive(true);
    }

    // Truce inputs are clamped so the agreement stays within the intended UI limits.
    public void IncreaseTruceAllowedSheep() { if (IsTruceUIAvailable()) { truceAllowedSheep = Mathf.Clamp(truceAllowedSheep + 1, 0, 2); RefreshUI(); } }
    public void DecreaseTruceAllowedSheep() { if (IsTruceUIAvailable()) { truceAllowedSheep = Mathf.Clamp(truceAllowedSheep - 1, 0, 2); RefreshUI(); } }
    public void IncreaseTruceRequiredRepair() { if (IsTruceUIAvailable()) { truceRequiredRepair = Mathf.Clamp(truceRequiredRepair + 1, 0, 2); RefreshUI(); } }
    public void DecreaseTruceRequiredRepair() { if (IsTruceUIAvailable()) { truceRequiredRepair = Mathf.Clamp(truceRequiredRepair - 1, 0, 2); RefreshUI(); } }
    public void IncreaseTruceTurnInterval() { if (IsTruceUIAvailable()) { truceTurnInterval = Mathf.Clamp(truceTurnInterval + 1, 1, 5); RefreshUI(); } }
    public void DecreaseTruceTurnInterval() { if (IsTruceUIAvailable()) { truceTurnInterval = Mathf.Clamp(truceTurnInterval - 1, 1, 5); RefreshUI(); } }

    /// <summary>
    /// Accepts the current truce proposal and records the conditions that both
    /// sides must follow for the rest of the run unless trust is broken.
    /// </summary>
    public void ProposeTruce()
    {
        if (!IsTruceUIAvailable())
            return;

        if (truceBroken)
        {
            AddLog("Truce proposal rejected. Trust has already been broken.");
            FlushTurnLog();
            RefreshUI();
            return;
        }

        if (truceProposed)
        {
            AddLog("Truce proposal rejected. A truce has already been proposed this run.");
            FlushTurnLog();
            RefreshUI();
            return;
        }

        truceProposed = true;
        truceActive = true;
        truceAcceptedTurn = turn;
        // This setup means a buy can be allowed immediately if the interval fits.
        playerLastTruceBuyTurn = turn - truceTurnInterval;

        AddLog($"Truce accepted. Both sides may buy up to {truceAllowedSheep} sheep every {truceTurnInterval} turn(s), and buying turns require at least {truceRequiredRepair} repair.");

        CloseTrucePanel();
        RefreshUI();
        FlushTurnLog();
    }

    /// <summary>
    /// Resolves a complete turn once the player commits their chosen action.
    /// </summary>
    public void EndTurn()
    {
        if (tutorialPanel != null && tutorialPanel.activeSelf)
            return;

        if (gameOver)
            return;

        BeginTurnLog();

        PlayerAction aiAction = ChooseAIAction(aiHome, playerHome, pasture, out string aiReason);
        if (truceActive)
            aiAction = EnforceTruceForAI(aiAction);

        AddLog($"--- TURN {turn} ---");
        AddLog($"AI decision: {aiAction.Summary()} because {aiReason}", LogChannel.AI);

        ResolveTurn(pendingPlayerAction, aiAction);
        pendingPlayerAction.Reset();

        FlushTurnLog();
        RefreshUI();
    }

    /// <summary>
    /// Chooses the AI's action using a simple rule-based strategy.
    /// The AI reacts to ecological risk first, then considers buildings and sheep.
    /// </summary>
    private PlayerAction ChooseAIAction(Home aiHome, Home playerHome, Pasture pasture, out string reason)
    {
        PlayerAction action = new PlayerAction();
        reason = "it held position";

        int totalSheep = playerHome.sheep + aiHome.sheep;
        float grassPressure = totalSheep * pasture.eatPerSheep;

        bool safePasture = pasture.health >= 0.6f && pasture.grass >= grassPressure;
        bool riskyPasture = pasture.health < 0.4f || pasture.grass < grassPressure;

        int aiIncomeNextTurn = aiHome.sheep * coinsPerSheep;
        int currentUpkeep = aiHome.TotalUpkeep(buildings);
        int reserveTarget = 2;

        if (riskyPasture)
        {
            // When the commons is stressed, the AI prioritises stabilising it.
            if (aiHome.coins >= 2)
            {
                action.repair = 2;
                reason = "the pasture was under pressure, so it repaired";
            }
            else if (aiHome.coins >= 1)
            {
                action.repair = 1;
                reason = "the pasture was under pressure, so it repaired";
            }

            // If the AI is part of the pressure problem, it reduces its flock.
            if (aiHome.sheep > playerHome.sheep)
            {
                action.sheep = -1;
                reason = "the pasture was under pressure, so it sold 1 sheep";
            }

            return action;
        }

        List<string> affordableSustainableBuildings = buildings
            .Where(kvp =>
                !aiHome.buildings.Contains(kvp.Key) &&
                aiHome.coins >= kvp.Value.cost &&
                WouldBuildingBeSustainable(aiHome, kvp.Key, aiIncomeNextTurn, currentUpkeep, reserveTarget))
            .Select(kvp => kvp.Key)
            .ToList();

        if (aiHome.VillageScore(buildings) < playerHome.VillageScore(buildings))
        {
            if (affordableSustainableBuildings.Count > 0)
            {
                // If behind on score, the AI prefers the strongest scoring
                // building it can realistically keep running.
                string bestBuilding = affordableSustainableBuildings
                    .OrderByDescending(b => buildings[b].score)
                    .ThenBy(b => buildings[b].cost)
                    .First();

                action.build = bestBuilding;
                reason = $"it was behind in village score, and {bestBuilding} looked affordable to maintain";
                return action;
            }
        }

        bool canSafelyBuySheep =
            safePasture &&
            aiHome.coins >= sheepCost &&
            (aiHome.coins - sheepCost + aiIncomeNextTurn - currentUpkeep) >= 0;

        if (canSafelyBuySheep && aiHome.sheep <= playerHome.sheep)
        {
            action.sheep = 1;
            reason = "the pasture looked safe, so it bought 1 sheep";
            return action;
        }

        if (safePasture && affordableSustainableBuildings.Count > 0)
        {
            // If the commons looks healthy, the AI may invest even when not behind.
            string cheapestBuilding = affordableSustainableBuildings
                .OrderBy(b => buildings[b].cost)
                .ThenByDescending(b => buildings[b].score)
                .First();

            action.build = cheapestBuilding;
            reason = $"the pasture looked safe, so it invested in a sustainable {cheapestBuilding}";
            return action;
        }

        return action;
    }

    /// <summary>
    /// Checks whether a new building would still leave the home able to cover
    /// upkeep and retain a small financial buffer next turn.
    /// </summary>
    private bool WouldBuildingBeSustainable(Home home, string buildingName, int nextIncome, int currentUpkeep, int reserveTarget)
    {
        BuildingData b = buildings[buildingName];
        int coinsAfterBuild = home.coins - b.cost;
        int upkeepAfterBuild = currentUpkeep + b.maintenance;

        return (coinsAfterBuild + nextIncome - upkeepAfterBuild) >= reserveTarget;
    }

    /// <summary>
    /// Applies both homes' actions, updates the pasture, pays income and upkeep,
    /// logs the results, and checks end-game conditions.
    /// </summary>
    private void ResolveTurn(PlayerAction playerAction, PlayerAction aiAction)
    {
        HomeActionResult playerResult = ApplyHomeAction(playerHome, playerAction);
        HomeActionResult aiResult = ApplyHomeAction(aiHome, aiAction);

        if (truceActive)
            EvaluateTruceCompliance(playerResult, aiResult);

        // Recovery happens before feeding, which gives repair and natural healing
        // a chance to help before the pasture is stressed again.
        float recovered = pasture.Recover();
        float growth = pasture.Grow();
        FeedResult feedResult = pasture.FeedHomes(new List<Home> { playerHome, aiHome });

        int playerIncome = playerHome.EarnIncome(coinsPerSheep);
        int aiIncome = aiHome.EarnIncome(coinsPerSheep);

        AddLog($"{playerHome.name} earned {playerIncome} coins");
        AddLog($"{aiHome.name} earned {aiIncome} coins");

        var playerMaintenance = playerHome.PayMaintenance(buildings);
        var aiMaintenance = aiHome.PayMaintenance(buildings);

        if (playerMaintenance.paid > 0)
            AddLog($"{playerHome.name} paid {playerMaintenance.paid} coins upkeep");
        if (playerMaintenance.removed.Count > 0)
            AddLog($"{playerHome.name} lost buildings: {string.Join(", ", playerMaintenance.removed)}");

        if (aiMaintenance.paid > 0)
            AddLog($"{aiHome.name} paid {aiMaintenance.paid} coins upkeep");
        if (aiMaintenance.removed.Count > 0)
            AddLog($"{aiHome.name} lost buildings: {string.Join(", ", aiMaintenance.removed)}");

        AddLog($"Grass regrew by {growth:0.0}");

        if (recovered > 0)
            AddLog($"Pasture recovered by {(recovered * 100f):0}%");

        AddLog($"Grass eaten: {feedResult.eaten:0.0}");
        AddLog($"Pasture health: {(pasture.health * 100f):0}%");

        if (feedResult.damaged)
            AddLog("Overgrazing damaged the pasture!");

        if (feedResult.sheepDied > 0)
            AddLog($"{feedResult.sheepDied} sheep died from lack of grass.");

        AddLog($"{playerHome.name} village score: {playerHome.VillageScore(buildings)}");
        AddLog($"{aiHome.name} village score: {aiHome.VillageScore(buildings)}");
        AppendCsvLogRow(playerResult, aiResult, feedResult);

        if (pasture.health <= lossHealthThreshold)
        {
            AddLog("The pasture has collapsed. Game over.");
            AnnounceResults(true);
            gameOver = true;
            return;
        }

        if (turn >= maxTurns)
        {
            AddLog("You reached the final turn.");
            AnnounceResults(false);
            gameOver = true;
            return;
        }

        turn++;
    }

    /// <summary>
    /// Applies a single home's chosen action and builds a human-readable summary
    /// of what actually happened after affordability and rule checks.
    /// </summary>
    private HomeActionResult ApplyHomeAction(Home home, PlayerAction action)
    {
        int requestedSheep = Mathf.RoundToInt(action.sheep);
        var sheepResult = home.BuySheep(action.sheep, sheepCost);

        int requestedRepair = Mathf.Max(0, action.repair);
        int spent = home.RepairPasture(pasture, action.repair, repairRate);

        string requestedBuild = string.IsNullOrEmpty(action.build) ? null : action.build.ToLower();
        int coinsBeforeBuild = home.coins;
        bool buildExists = !string.IsNullOrEmpty(requestedBuild) && buildings.ContainsKey(requestedBuild);
        bool alreadyBuilt = buildExists && home.buildings.Contains(requestedBuild);
        int buildCost = buildExists ? buildings[requestedBuild].cost : 0;
        bool built = home.BuildStructure(action.build, buildings);

        List<string> actionParts = new List<string>();

        if (sheepResult.bought > 0)
            actionParts.Add($"bought {sheepResult.bought} sheep");

        if (requestedSheep > 0 && sheepResult.bought < requestedSheep)
            actionParts.Add($"could only afford {sheepResult.bought} of {requestedSheep} sheep");

        if (sheepResult.sold > 0)
            actionParts.Add($"sold {sheepResult.sold} sheep");

        if (spent > 0)
        {
            if (spent < requestedRepair)
                actionParts.Add($"repair was limited by remaining coins, so only {spent} of {requestedRepair} coins were spent");
            else
                actionParts.Add($"spent {spent} coins repairing pasture");
        }
        else if (requestedRepair > 0)
        {
            // Repair happens after sheep trading, so earlier spending may leave
            // too few coins for the full planned repair.
            actionParts.Add("could not afford any pasture repair after earlier spending");
        }

        if (!string.IsNullOrEmpty(action.build))
        {
            if (built)
            {
                actionParts.Add($"built a {requestedBuild}");
            }
            else if (!buildExists)
            {
                actionParts.Add($"could not build {action.build}");
            }
            else if (alreadyBuilt)
            {
                actionParts.Add($"already had a {requestedBuild}, so build failed");
            }
            else if (coinsBeforeBuild < buildCost)
            {
                actionParts.Add($"could not afford {requestedBuild} after earlier spending ({coinsBeforeBuild}/{buildCost} coins)");
            }
            else
            {
                actionParts.Add($"could not build {requestedBuild}");
            }
        }

        if (actionParts.Count == 0)
            actionParts.Add("did nothing");

        AddLog($"{home.name}: {string.Join(", ", actionParts)}");

        if (truceActive && home == playerHome && sheepResult.bought > 0)
            playerLastTruceBuyTurn = turn;

        return new HomeActionResult
        {
            home = home,
            sheepChange = sheepResult.bought - sheepResult.sold,
            sheepBought = sheepResult.bought,
            repairSpent = spent,
            builtStructure = built ? requestedBuild : null
        };
    }

    /// <summary>
    /// Prepares the final results screen and final log messages for either a
    /// normal ending or a pasture-collapse ending.
    /// </summary>
    private void AnnounceResults(bool collapsed)
    {
        string resultsSummary =
            $"{playerHome.name}\n" +
            $"Sheep: {playerHome.sheep}\n" +
            $"Coins: {playerHome.coins}\n" +
            $"Buildings: {playerHome.BuildingSummary()}\n" +
            $"Upkeep: {playerHome.TotalUpkeep(buildings)}\n" +
            $"Village score: {playerHome.VillageScore(buildings)}\n\n" +
            $"{aiHome.name}\n" +
            $"Sheep: {aiHome.sheep}\n" +
            $"Coins: {aiHome.coins}\n" +
            $"Buildings: {aiHome.BuildingSummary()}\n" +
            $"Upkeep: {aiHome.TotalUpkeep(buildings)}\n" +
            $"Village score: {aiHome.VillageScore(buildings)}";

        AddLog("", LogChannel.System);
        AddLog("--- FINAL RESULTS ---", LogChannel.System);

        AddLog($"{playerHome.name}:", LogChannel.Player);
        AddLog($"  Sheep: {playerHome.sheep}", LogChannel.Player);
        AddLog($"  Coins: {playerHome.coins}", LogChannel.Player);
        AddLog($"  Buildings: {playerHome.BuildingSummary()}", LogChannel.Player);
        AddLog($"  Upkeep: {playerHome.TotalUpkeep(buildings)}", LogChannel.Player);
        AddLog($"  Village score: {playerHome.VillageScore(buildings)}", LogChannel.Player);

        AddLog($"{aiHome.name}:", LogChannel.AI);
        AddLog($"  Sheep: {aiHome.sheep}", LogChannel.AI);
        AddLog($"  Coins: {aiHome.coins}", LogChannel.AI);
        AddLog($"  Buildings: {aiHome.BuildingSummary()}", LogChannel.AI);
        AddLog($"  Upkeep: {aiHome.TotalUpkeep(buildings)}", LogChannel.AI);
        AddLog($"  Village score: {aiHome.VillageScore(buildings)}", LogChannel.AI);

        if (collapsed)
        {
            if (gameOverTitleText != null)
                gameOverTitleText.text = "Commons Collapsed";

            if (gameOverResultsText != null)
                gameOverResultsText.text = resultsSummary + "\n\nOutcome: the commons collapsed before long-term settlement growth could be secured.";

            if (gameOverPanel != null)
                gameOverPanel.SetActive(true);
            if (gameplayUIRoot != null)
                gameplayUIRoot.SetActive(false);

            AddLog("Outcome: the commons collapsed before long-term settlement growth could be secured.");
            SaveCsvLog();
            return;
        }

        // The winner is chosen by village score first, then by coins as a tie-break.
        List<Home> ranked = new List<Home> { playerHome, aiHome }
            .OrderByDescending(h => h.VillageScore(buildings))
            .ThenByDescending(h => h.coins)
            .ToList();

        if (gameOverTitleText != null)
            gameOverTitleText.text = "Game Over";

        if (gameOverResultsText != null)
            gameOverResultsText.text = resultsSummary + $"\n\nWinner: {ranked[0].name}\nSuccess means sustaining the shared pasture while growing the village.";

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);
        if (gameplayUIRoot != null)
            gameplayUIRoot.SetActive(false);

        AddLog($"Winner: {ranked[0].name}");
        AddLog("Success means sustaining the shared pasture while growing the village.");
        SaveCsvLog();
    }

    /// <summary>
    /// Synchronises all visible UI elements with the current game state.
    /// </summary>
    private void RefreshUI()
    {
        if (turnText != null)
            turnText.text = $"Turn: {turn}/{maxTurns}";

        if (playerStatsText != null)
        {
            playerStatsText.text =
                $"PLAYER\n" +
                $"Sheep: {playerHome.sheep}\n" +
                $"Coins: {playerHome.coins}\n" +
                $"Buildings: {playerHome.BuildingSummary()}\n" +
                $"Upkeep: {playerHome.TotalUpkeep(buildings)}\n" +
                $"Village Score: {playerHome.VillageScore(buildings)}";
        }

        if (aiStatsText != null)
        {
            aiStatsText.text =
                $"AI HOME\n" +
                $"Sheep: {aiHome.sheep}\n" +
                $"Coins: {aiHome.coins}\n" +
                $"Buildings: {aiHome.BuildingSummary()}\n" +
                $"Upkeep: {aiHome.TotalUpkeep(buildings)}\n" +
                $"Village Score: {aiHome.VillageScore(buildings)}";
        }

        if (pastureStatsText != null)
        {
            pastureStatsText.text =
                $"PASTURE\n" +
                $"Grass: {pasture.grass:0.0}/{pasture.maxGrass}\n" +
                $"Health: {(pasture.health * 100f):0}%";
        }

        if (pendingActionText != null)
            pendingActionText.text = $"Selected Action: {pendingPlayerAction.Summary()}";

        if (sheepSelectionText != null)
            sheepSelectionText.text = pendingPlayerAction.sheep > 0 ? "Buy 1" : pendingPlayerAction.sheep < 0 ? "Sell 1" : "No change";

        if (repairValueText != null)
            repairValueText.text = pendingPlayerAction.repair.ToString();

        if (buildSelectionText != null)
            buildSelectionText.text = string.IsNullOrEmpty(pendingPlayerAction.build) ? "None" : pendingPlayerAction.build;

        if (truceSheepValueText != null)
            truceSheepValueText.text = truceAllowedSheep.ToString();

        if (truceRepairValueText != null)
            truceRepairValueText.text = truceRequiredRepair.ToString();

        if (truceTurnIntervalValueText != null)
            truceTurnIntervalValueText.text = truceTurnInterval.ToString();

        if (truceStatusText != null)
        {
            if (truceBroken)
            {
                truceStatusText.text = "Truce: BROKEN";
            }
            else if (truceActive)
            {
                int turnsSinceLastPlayerTruceBuy = playerLastTruceBuyTurn < 0 ? truceTurnInterval : turn - playerLastTruceBuyTurn;
                int turnsUntilNextBuy = Mathf.Max(0, truceTurnInterval - turnsSinceLastPlayerTruceBuy);
                string intervalText = turnsUntilNextBuy > 0
                    ? $" | Next buy in {turnsUntilNextBuy} turn(s)"
                    : " | Sheep buy allowed this turn";
                truceStatusText.text = $"Truce: ON | Buy up to {truceAllowedSheep} sheep every {truceTurnInterval} turns | Repair at least {truceRequiredRepair} on sheep-buy turns{intervalText}";
            }
            else
            {
                truceStatusText.text = "Truce: OFF";
            }
        }

        bool showTruceUI = IsTruceUIAvailable();

        if (truceButton != null)
            truceButton.SetActive(showTruceUI);

        if (!showTruceUI)
            CloseTrucePanel();

        if (worldView != null)
            worldView.UpdateWorld(playerHome, aiHome, pasture, buildings);
    }

    /// <summary>
    /// Opens the first tutorial page and hides the main gameplay panel.
    /// </summary>
    private void ShowTutorial()
    {
        tutorialPage = 0;

        if (tutorialPanel != null)
            tutorialPanel.SetActive(true);

        if (gameplayUIRoot != null)
            gameplayUIRoot.SetActive(false);

        UpdateTutorialPage();
    }

    /// <summary>
    /// Refreshes the tutorial text and navigation buttons for the current page.
    /// </summary>
    private void UpdateTutorialPage()
    {
        if (tutorialTitleText != null)
            tutorialTitleText.text = tutorialTitles[tutorialPage];

        if (tutorialBodyText != null)
            tutorialBodyText.text = tutorialBodies[tutorialPage];

        if (tutorialBackButton != null)
            tutorialBackButton.SetActive(tutorialPage > 0);

        if (tutorialNextButton != null)
            tutorialNextButton.SetActive(tutorialPage < tutorialTitles.Length - 1);

        if (tutorialStartButton != null)
            tutorialStartButton.SetActive(tutorialPage == tutorialTitles.Length - 1);
    }

    /// <summary>
    /// Advances the tutorial by one page if possible.
    /// </summary>
    public void TutorialNext()
    {
        if (tutorialPage < tutorialTitles.Length - 1)
        {
            tutorialPage++;
            UpdateTutorialPage();
        }
    }

    /// <summary>
    /// Moves back one tutorial page if possible.
    /// </summary>
    public void TutorialBack()
    {
        if (tutorialPage > 0)
        {
            tutorialPage--;
            UpdateTutorialPage();
        }
    }

    /// <summary>
    /// Closes the tutorial and enables the main game interface.
    /// </summary>
    public void StartGameFromTutorial()
    {
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);

        if (gameplayUIRoot != null)
            gameplayUIRoot.SetActive(true);

        AddLog("Tutorial complete. Choose your action and press End Turn.");
        FlushTurnLog();
        RefreshUI();
    }

    /// <summary>
    /// Returns true only when the truce interface should be interactable.
    /// </summary>
    private bool IsTruceUIAvailable()
    {
        bool tutorialActive = tutorialPanel != null && tutorialPanel.activeSelf;
        return !gameOver && !tutorialActive && !truceProposed;
    }

    /// <summary>
    /// Determines whether the current turn is one on which sheep buying is
    /// permitted under the truce agreement.
    /// </summary>
    private bool IsTruceBuyTurn()
    {
        if (!truceActive || truceAcceptedTurn < 0)
            return false;

        return (turn - truceAcceptedTurn) % truceTurnInterval == 0;
    }

    /// <summary>
    /// Forces the AI's action to comply with the agreed truce terms.
    /// </summary>
    private PlayerAction EnforceTruceForAI(PlayerAction action)
    {
        if (!IsTruceBuyTurn())
        {
            action.sheep = 0;
            return action;
        }

        action.sheep = Mathf.Clamp(action.sheep, 0, truceAllowedSheep);

        if (action.sheep > 0)
            action.repair = Mathf.Max(action.repair, truceRequiredRepair);

        return action;
    }

    /// <summary>
    /// Checks both homes after acting to see whether either has violated the truce.
    /// </summary>
    private void EvaluateTruceCompliance(HomeActionResult playerResult, HomeActionResult aiResult)
    {
        if (IsTruceBrokenBy(playerResult) || IsTruceBrokenBy(aiResult))
        {
            truceActive = false;
            truceBroken = true;
            AddLog("Truce broken. Trust is lost for the rest of the run.");
        }
    }

    /// <summary>
    /// A truce is broken only by buying sheep outside the agreement's limits.
    /// </summary>
    private bool IsTruceBrokenBy(HomeActionResult result)
    {
        if (result.sheepBought <= 0)
            return false;

        if (!IsTruceBuyTurn())
            return true;

        if (result.sheepBought > truceAllowedSheep)
            return true;

        return result.repairSpent < truceRequiredRepair;
    }

     /// <summary>
    /// Clears the turn logs before writing the next turn's messages.
    /// </summary>
    private void BeginTurnLog()
    {
        playerLogMessages.Clear();
        aiLogMessages.Clear();
        systemLogMessages.Clear();
    }

    /// <summary>
    /// Pushes the current log buffers into their corresponding UI text fields.
    /// </summary>
    private void FlushTurnLog()
    {
        if (playerLogText != null)
            playerLogText.text = string.Join("\n", playerLogMessages);

        if (aiLogText != null)
            aiLogText.text = string.Join("\n", aiLogMessages);

        if (systemLogText != null)
            systemLogText.text = string.Join("\n", systemLogMessages);
    }

    /// <summary>
    /// Routes a message to the correct log by inspecting its wording.
    /// This avoids needing to specify a channel every time.
    /// </summary>
    private void AddLog(string message)
    {
        if (playerHome != null &&
            (message.StartsWith($"{playerHome.name}:") ||
             message.StartsWith($"{playerHome.name} earned") ||
             message.StartsWith($"{playerHome.name} paid") ||
             message.StartsWith($"{playerHome.name} lost") ||
             message.StartsWith($"{playerHome.name} village score")))
        {
            playerLogMessages.Add(message);
            return;
        }

        if (aiHome != null &&
            (message.StartsWith($"{aiHome.name}:") ||
             message.StartsWith($"{aiHome.name} earned") ||
             message.StartsWith($"{aiHome.name} paid") ||
             message.StartsWith($"{aiHome.name} lost") ||
             message.StartsWith($"{aiHome.name} village score") ||
             message.StartsWith("AI decision:")))
        {
            aiLogMessages.Add(message);
            return;
        }

        systemLogMessages.Add(message);
    }

    /// <summary>
    /// Adds a message directly to a chosen log channel.
    /// </summary>
    private void AddLog(string message, LogChannel channel)
    {
        switch (channel)
        {
            case LogChannel.Player:
                playerLogMessages.Add(message);
                break;
            case LogChannel.AI:
                aiLogMessages.Add(message);
                break;
            default:
                systemLogMessages.Add(message);
                break;
        }
    }

    /// <summary>
    /// Clears all current log messages from memory and from the visible UI.
    /// </summary>
    private void ClearLog()
    {
        playerLogMessages.Clear();
        aiLogMessages.Clear();
        systemLogMessages.Clear();

        if (playerLogText != null)
            playerLogText.text = "";

        if (aiLogText != null)
            aiLogText.text = "";

        if (systemLogText != null)
            systemLogText.text = "";
    }

    /// <summary>
    /// Starts a new CSV run log and writes the header row.
    /// </summary>
    private void InitializeCsvLog()
    {
        csvLogLines.Clear();
        csvLogLines.Add("Turn,PlayerSheep,PlayerCoins,PlayerScore,PlayerUpkeep,AISheep,AICoins,AIScore,AIUpkeep,Grass,Health,TruceActive,TruceBroken,PlayerSheepChange,PlayerRepair,PlayerBuild,AISheepChange,AIRepair,AIBuild,Overgrazing,SheepDied");
        csvLogFilePath = Path.Combine(
            Application.persistentDataPath,
            $"commons_run_{DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}.csv");
    }

    /// <summary>
    /// Appends one structured record of the finished turn to the CSV log.
    /// </summary>
    private void AppendCsvLogRow(HomeActionResult playerResult, HomeActionResult aiResult, FeedResult feedResult)
    {
        csvLogLines.Add(string.Join(",",
            turn,
            playerHome.sheep,
            playerHome.coins,
            playerHome.VillageScore(buildings),
            playerHome.TotalUpkeep(buildings),
            aiHome.sheep,
            aiHome.coins,
            aiHome.VillageScore(buildings),
            aiHome.TotalUpkeep(buildings),
            pasture.grass.ToString("0.0", CultureInfo.InvariantCulture),
            pasture.health.ToString("0.000", CultureInfo.InvariantCulture),
            truceActive,
            truceBroken,
            playerResult.sheepChange,
            playerResult.repairSpent,
            CsvValue(playerResult.builtStructure),
            aiResult.sheepChange,
            aiResult.repairSpent,
            CsvValue(aiResult.builtStructure),
            feedResult.damaged,
            feedResult.sheepDied));
    }

    /// <summary>
    /// Writes the accumulated CSV log to disk at the end of a run.
    /// </summary>
    private void SaveCsvLog()
    {
        if (csvLogLines.Count == 0 || string.IsNullOrEmpty(csvLogFilePath))
            return;

        File.WriteAllLines(csvLogFilePath, csvLogLines);
        Debug.Log($"Game CSV saved to: {csvLogFilePath}");
    }

    /// <summary>
    /// Prevents null values from appearing literally in CSV output.
    /// </summary>
    private string CsvValue(string value)
    {
        return string.IsNullOrEmpty(value) ? "" : value;
    }

    /// <summary>
    /// Stores the practical outcome of one home's turn after affordability rules
    /// and game constraints have been applied.
    /// </summary>
    private class HomeActionResult
    {
        public Home home;
        public int sheepChange;
        public int sheepBought;
        public int repairSpent;
        public string builtStructure;
    }
}
