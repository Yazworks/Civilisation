using UnityEngine;

public class CommonsUI : MonoBehaviour
{
    public CommonsGameManager gameManager;

    public void BuySheep() => gameManager.SelectBuySheep();
    public void SellSheep() => gameManager.SelectSellSheep();
    public void NoSheepChange() => gameManager.SelectNoSheepChange();

    public void IncreaseRepair() => gameManager.IncreaseRepair();
    public void DecreaseRepair() => gameManager.DecreaseRepair();
    public void Repair1() => gameManager.SelectRepair1();
    public void Repair2() => gameManager.SelectRepair2();

    public void BuildNone() => gameManager.ClearBuildSelection();
    public void ClearBuildSelection() => gameManager.ClearBuildSelection();
    public void OpenBuildMenu() => gameManager.OpenBuildMenu();
    public void CloseBuildMenu() => gameManager.CloseBuildMenu();
    public void BuildGarden() => gameManager.SelectBuildGarden();
    public void BuildFountain() => gameManager.SelectBuildFountain();
    public void BuildStatue() => gameManager.SelectBuildStatue();
    public void BuildLibrary() => gameManager.SelectBuildLibrary();
    public void OpenTrucePanel() => gameManager.OpenTrucePanel();
    public void CloseTrucePanel() => gameManager.CloseTrucePanel();
    public void IncreaseTruceAllowedSheep() => gameManager.IncreaseTruceAllowedSheep();
    public void DecreaseTruceAllowedSheep() => gameManager.DecreaseTruceAllowedSheep();
    public void IncreaseTruceRequiredRepair() => gameManager.IncreaseTruceRequiredRepair();
    public void DecreaseTruceRequiredRepair() => gameManager.DecreaseTruceRequiredRepair();
    public void IncreaseTruceTurnInterval() => gameManager.IncreaseTruceTurnInterval();
    public void DecreaseTruceTurnInterval() => gameManager.DecreaseTruceTurnInterval();
    public void ProposeTruce() => gameManager.ProposeTruce();

    public void EndTurn() => gameManager.EndTurn();
    public void ResetGame() => gameManager.ResetGame();

    public void TutorialNext() => gameManager.TutorialNext();
    public void TutorialBack() => gameManager.TutorialBack();
    public void StartGameFromTutorial() => gameManager.StartGameFromTutorial();
}
