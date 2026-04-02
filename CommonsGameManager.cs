using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TMPro;

public class CommonsGameManager : MonoBehaviour
{
    [Header("UI")]
    public TMP_Text logText;
    public TMP_Text playerStatsText;
    public TMP_Text aiStatsText;
    public TMP_Text pastureStatsText;
    public TMP_Text turnText;
    public TMP_Text pendingActionText;

    [Header("Tutorial UI")]
    public GameObject tutorialPanel;
    public TMP_Text tutorialTitleText;
    public TMP_Text tutorialBodyText;
    public GameObject tutorialBackButton;
    public GameObject tutorialNextButton;
    public GameObject tutorialStartButton;
    public GameObject gameplayUIRoot;

    private int tutorialPage = 0;

    private string[] tutorialTitles =
    {
        "Welcome",
        "Your Goal",
        "Actions",
        "Important Rule",
        "Winning"
    };

    private string[] tutorialBodies =
    {
        "Welcome to the Commons Game. You and the AI share one pasture.",
        "Your goal is to grow your village while keeping the shared pasture healthy.",
        "Each turn, you can choose whether to buy or sell sheep, repair the pasture, and build a structure.",
        "More sheep can earn more coins, but too many sheep will eat too much grass and damage the pasture.",
        "At the end, the winner is the home with the best village score. But if the pasture collapses, the commons fails."
    };

    [Header("Optional World View")]
    public SimpleWorldView worldView;

    [Header("Game Settings")]
    public int sheepCost = 3;
    public int coinsPerSheep = 1;
    public float repairRate = 0.05f;
    public int maxTurns = 20;
    public float lossHealthThreshold = 0.15f;

    private Dictionary<string, BuildingData> buildings;

    private Home playerHome;
    private Home aiHome;
    private Pasture pasture;

    private int turn = 1;
    private bool gameOver = false;

    private readonly List<string> turnLogMessages = new List<string>();

    private PlayerAction pendingPlayerAction = new PlayerAction();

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

        public (int bought, int sold) BuySheep(int amount, int sheepCost)
        {
            amount = Mathf.RoundToInt(amount);
            int bought = 0;
            int sold = 0;

            if (amount > 0)
            {
                int affordable = Mathf.Min(amount, coins / sheepCost);
                sheep += affordable;
                coins -= affordable * sheepCost;
                bought = affordable;
            }
            else if (amount < 0)
            {
                sold = Mathf.Min(-amount, sheep);
                sheep -= sold;
                coins += sold * sheepCost;
            }

            return (bought, sold);
        }

        public int EarnIncome(int coinsPerSheep)
        {
            int earned = sheep * coinsPerSheep;
            coins += earned;
            return earned;
        }

        public int RepairPasture(Pasture pasture, int amount, float repairRate)
        {
            amount = Mathf.Max(0, amount);
            int spent = Mathf.Min(amount, coins);
            coins -= spent;
            pasture.health = Mathf.Min(1f, pasture.health + spent * repairRate);
            return spent;
        }

        public bool BuildStructure(string buildingName, Dictionary<string, BuildingData> buildingDefs)
        {
            if (string.IsNullOrEmpty(buildingName))
                return false;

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

        public string BuildingSummary()
        {
            return buildings.Count == 0 ? "none" : string.Join(", ", buildings);
        }
    }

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

        public float Grow()
        {
            float growth = regrow * health;
            grass = Mathf.Min(maxGrass, grass + growth);
            return growth;
        }

        public float Recover()
        {
            float oldHealth = health;
            health = Mathf.Min(1f, health + recoveryRate);
            return health - oldHealth;
        }

        public float Damage()
        {
            float oldHealth = health;
            health = Mathf.Max(0f, health - damageRate);
            return oldHealth - health;
        }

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
                Damage();
                damaged = true;
            }

            int sheepDied = 0;
            if (demand > 0f && eaten < demand)
            {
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

    public class FeedResult
    {
        public int totalSheep;
        public float demand;
        public float eaten;
        public bool damaged;
        public int sheepDied;
    }

    [Serializable]
    public class PlayerAction
    {
        public int sheep = 0;
        public int repair = 0;
        public string build = null;

        public void Reset()
        {
            sheep = 0;
            repair = 0;
            build = null;
        }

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

    private void Start()
    {
        ResetGame();
    }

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
        pendingPlayerAction.Reset();

        ClearLog();
        AddLog("Game ready.");
        FlushTurnLog();

        ShowTutorial();
        RefreshUI();
    }

    public void SelectBuySheep() { if (!gameOver) { pendingPlayerAction.sheep = pendingPlayerAction.sheep == 1 ? 0 : 1; RefreshUI(); } }
    public void SelectSellSheep() { if (!gameOver) { pendingPlayerAction.sheep = pendingPlayerAction.sheep == -1 ? 0 : -1; RefreshUI(); } }
    public void SelectNoSheepChange() { if (!gameOver) { pendingPlayerAction.sheep = 0; RefreshUI(); } }

    public void IncreaseRepair() { if (!gameOver) { pendingPlayerAction.repair = Mathf.Min(2, pendingPlayerAction.repair + 1); RefreshUI(); } }
    public void DecreaseRepair() { if (!gameOver) { pendingPlayerAction.repair = Mathf.Max(0, pendingPlayerAction.repair - 1); RefreshUI(); } }
    public void SelectRepair1() { if (!gameOver) { pendingPlayerAction.repair = 1; RefreshUI(); } }
    public void SelectRepair2() { if (!gameOver) { pendingPlayerAction.repair = 2; RefreshUI(); } }

    public void ClearBuildSelection() { if (!gameOver) { pendingPlayerAction.build = null; RefreshUI(); } }
    public void SelectBuildGarden() { if (!gameOver) { pendingPlayerAction.build = "garden"; RefreshUI(); } }
    public void SelectBuildFountain() { if (!gameOver) { pendingPlayerAction.build = "fountain"; RefreshUI(); } }
    public void SelectBuildStatue() { if (!gameOver) { pendingPlayerAction.build = "statue"; RefreshUI(); } }
    public void SelectBuildLibrary() { if (!gameOver) { pendingPlayerAction.build = "library"; RefreshUI(); } }

    public void EndTurn()
    {
        if (tutorialPanel != null && tutorialPanel.activeSelf)
            return;

        if (gameOver)
            return;

        BeginTurnLog();

        PlayerAction aiAction = ChooseAIAction(aiHome, playerHome, pasture, out string aiReason);

        AddLog($"--- TURN {turn} ---");
        AddLog($"AI decision: {aiAction.Summary()} because {aiReason}");

        ResolveTurn(pendingPlayerAction, aiAction);
        pendingPlayerAction.Reset();

        FlushTurnLog();
        RefreshUI();
    }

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

    private bool WouldBuildingBeSustainable(Home home, string buildingName, int nextIncome, int currentUpkeep, int reserveTarget)
    {
        BuildingData b = buildings[buildingName];
        int coinsAfterBuild = home.coins - b.cost;
        int upkeepAfterBuild = currentUpkeep + b.maintenance;

        return (coinsAfterBuild + nextIncome - upkeepAfterBuild) >= reserveTarget;
    }

    private void ResolveTurn(PlayerAction playerAction, PlayerAction aiAction)
    {
        ApplyHomeAction(playerHome, playerAction);
        ApplyHomeAction(aiHome, aiAction);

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

    private void ApplyHomeAction(Home home, PlayerAction action)
    {
        var sheepResult = home.BuySheep(action.sheep, sheepCost);
        int spent = home.RepairPasture(pasture, action.repair, repairRate);
        bool built = home.BuildStructure(action.build, buildings);

        List<string> actionParts = new List<string>();

        if (sheepResult.bought > 0)
            actionParts.Add($"bought {sheepResult.bought} sheep");

        if (sheepResult.sold > 0)
            actionParts.Add($"sold {sheepResult.sold} sheep");

        if (spent > 0)
            actionParts.Add($"spent {spent} coins repairing pasture");

        if (!string.IsNullOrEmpty(action.build))
        {
            if (built) actionParts.Add($"built a {action.build}");
            else actionParts.Add($"could not build {action.build}");
        }

        if (actionParts.Count == 0)
            actionParts.Add("did nothing");

        AddLog($"{home.name}: {string.Join(", ", actionParts)}");
    }

    private void AnnounceResults(bool collapsed)
    {
        AddLog("");
        AddLog("--- FINAL RESULTS ---");

        AddLog($"{playerHome.name}:");
        AddLog($"  Sheep: {playerHome.sheep}");
        AddLog($"  Coins: {playerHome.coins}");
        AddLog($"  Buildings: {playerHome.BuildingSummary()}");
        AddLog($"  Upkeep: {playerHome.TotalUpkeep(buildings)}");
        AddLog($"  Village score: {playerHome.VillageScore(buildings)}");

        AddLog($"{aiHome.name}:");
        AddLog($"  Sheep: {aiHome.sheep}");
        AddLog($"  Coins: {aiHome.coins}");
        AddLog($"  Buildings: {aiHome.BuildingSummary()}");
        AddLog($"  Upkeep: {aiHome.TotalUpkeep(buildings)}");
        AddLog($"  Village score: {aiHome.VillageScore(buildings)}");

        if (collapsed)
        {
            AddLog("Outcome: the commons collapsed before long-term settlement growth could be secured.");
            return;
        }

        List<Home> ranked = new List<Home> { playerHome, aiHome }
            .OrderByDescending(h => h.VillageScore(buildings))
            .ThenByDescending(h => h.coins)
            .ToList();

        AddLog($"Winner: {ranked[0].name}");
        AddLog("Success means sustaining the shared pasture while growing the village.");
    }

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

        if (worldView != null)
            worldView.UpdateWorld(playerHome, aiHome, pasture, buildings);
    }

    private void ShowTutorial()
    {
        tutorialPage = 0;

        if (tutorialPanel != null)
            tutorialPanel.SetActive(true);

        if (gameplayUIRoot != null)
            gameplayUIRoot.SetActive(false);

        UpdateTutorialPage();
    }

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

    public void TutorialNext()
    {
        if (tutorialPage < tutorialTitles.Length - 1)
        {
            tutorialPage++;
            UpdateTutorialPage();
        }
    }

    public void TutorialBack()
    {
        if (tutorialPage > 0)
        {
            tutorialPage--;
            UpdateTutorialPage();
        }
    }

    public void StartGameFromTutorial()
    {
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);

        if (gameplayUIRoot != null)
            gameplayUIRoot.SetActive(true);

        AddLog("Tutorial complete. Choose your action and press End Turn.");
        FlushTurnLog();
    }

    private void BeginTurnLog()
    {
        turnLogMessages.Clear();
    }

    private void FlushTurnLog()
    {
        if (logText == null)
            return;

        logText.text = string.Join("\n", turnLogMessages);
    }

    private void AddLog(string message)
    {
        turnLogMessages.Add(message);
    }

    private void ClearLog()
    {
        turnLogMessages.Clear();

        if (logText != null)
            logText.text = "";
    }
}
