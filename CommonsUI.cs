using UnityEngine;

/// <summary>
/// Acts as a lightweight UI wrapper between Unity button events and the main game manager.
/// This script keeps the Canvas buttons simple by forwarding each button press to the
/// relevant method inside <see cref="CommonsGameManager"/>, where the actual game logic is handled.
/// </summary>
public class CommonsUI : MonoBehaviour
{
    /// <summary>
    /// Reference to the main game controller. This is assigned in the Unity Inspector
    /// so that UI buttons can communicate with the core gameplay script.
    /// </summary>
    public CommonsGameManager gameManager;

    // Sheep action buttons. These update the player's pending sheep choice for the turn.
    public void BuySheep() => gameManager.SelectBuySheep();
    public void SellSheep() => gameManager.SelectSellSheep();
    public void NoSheepChange() => gameManager.SelectNoSheepChange();

    // Repair buttons. These allow the player to adjust or directly select repair actions.
    public void IncreaseRepair() => gameManager.IncreaseRepair();
    public void DecreaseRepair() => gameManager.DecreaseRepair();
    public void Repair1() => gameManager.SelectRepair1();
    public void Repair2() => gameManager.SelectRepair2();

    // Building menu buttons. These either open/close the menu or select a specific building.
    public void BuildNone() => gameManager.ClearBuildSelection();
    public void ClearBuildSelection() => gameManager.ClearBuildSelection();
    public void OpenBuildMenu() => gameManager.OpenBuildMenu();
    public void CloseBuildMenu() => gameManager.CloseBuildMenu();
    public void BuildGarden() => gameManager.SelectBuildGarden();
    public void BuildFountain() => gameManager.SelectBuildFountain();
    public void BuildStatue() => gameManager.SelectBuildStatue();
    public void BuildLibrary() => gameManager.SelectBuildLibrary();

    // Truce panel controls. These are kept separate from the main game logic so the UI remains easy to wire.
    public void OpenTrucePanel() => gameManager.OpenTrucePanel();
    public void CloseTrucePanel() => gameManager.CloseTrucePanel();
    public void IncreaseTruceAllowedSheep() => gameManager.IncreaseTruceAllowedSheep();
    public void DecreaseTruceAllowedSheep() => gameManager.DecreaseTruceAllowedSheep();
    public void IncreaseTruceRequiredRepair() => gameManager.IncreaseTruceRequiredRepair();
    public void DecreaseTruceRequiredRepair() => gameManager.DecreaseTruceRequiredRepair();
    public void IncreaseTruceTurnInterval() => gameManager.IncreaseTruceTurnInterval();
    public void DecreaseTruceTurnInterval() => gameManager.DecreaseTruceTurnInterval();
    public void ProposeTruce() => gameManager.ProposeTruce();

    // Main progression controls for confirming a turn or restarting the simulation.
    public void EndTurn() => gameManager.EndTurn();
    public void ResetGame() => gameManager.ResetGame();

    // Tutorial navigation controls used before the main game begins.
    public void TutorialNext() => gameManager.TutorialNext();
    public void TutorialBack() => gameManager.TutorialBack();
    public void StartGameFromTutorial() => gameManager.StartGameFromTutorial();
}
