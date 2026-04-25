using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles the visual representation of the game world based on the current simulation state.
/// This script does not contain the core game rules; instead, it reads values from the
/// <see cref="CommonsGameManager"/> and updates sheep, buildings, and pasture visuals accordingly.
/// </summary>
public class SimpleWorldView : MonoBehaviour
{
    [Header("Scene References")]
    /// <summary>
    /// Root transform for the player's home area in the scene.
    /// </summary>
    public Transform playerHomeRoot;
    /// <summary>
    /// Root transform for the AI home area in the scene.
    /// </summary>
    public Transform aiHomeRoot;
    /// <summary>
    /// Visual object representing the shared pasture. Its scale changes according to grass and health values.
    /// </summary>
    public Transform pastureVisual;
    /// <summary>
    /// Parent transform used to organise spawned player sheep markers.
    /// </summary>
    public Transform playerSheepRoot;
    /// <summary>
    /// Parent transform used to organise spawned AI sheep markers.
    /// </summary>
    public Transform aiSheepRoot;
    /// <summary>
    /// Parent transform used for buildings owned by the player.
    /// </summary>
    public Transform playerBuildingRoot;
    /// <summary>
    /// Parent transform used for buildings owned by the AI.
    /// </summary>
    public Transform aiBuildingRoot;


    [Header("Sheep")]
    /// <summary>
    /// Default sheep prefab used for most sheep markers in the world.
    /// </summary>
    public GameObject sheepMarkerPrefab;
    /// <summary>
    /// Alternative sheep prefab used every fifth sheep to create visual variation and a stronger sense of ownership.
    /// </summary>
    public GameObject blackSheepPrefab;

    [Header("Building Prefabs")]
    /// <summary>
    /// Prefab spawned when a garden has been built.
    /// </summary>
    public GameObject gardenPrefab;
    /// <summary>
    /// Prefab spawned when a fountain has been built.
    /// </summary>
    public GameObject fountainPrefab;
    /// <summary>
    /// Prefab spawned when a statue has been built.
    /// </summary>
    public GameObject statuePrefab;
    /// <summary>
    /// Prefab spawned when a library has been built.
    /// </summary>
    public GameObject libraryPrefab;

    // Pools of spawned sheep objects are kept so the script can reuse and hide objects rather than constantly destroying them.
    private readonly List<GameObject> spawnedPlayerSheep = new List<GameObject>();
    private readonly List<GameObject> spawnedAiSheep = new List<GameObject>();

    // Dictionaries track which building visuals are currently active for each side of the game.
    private readonly Dictionary<string, GameObject> playerBuildingObjects = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, GameObject> aiBuildingObjects = new Dictionary<string, GameObject>();

    /// <summary>
    /// Updates all world visuals to match the latest game state. This includes sheep counts,
    /// constructed buildings, and the pasture's visible size based on grass and health.
    /// </summary>
    /// <param name="playerHome">The player's current home data.</param>
    /// <param name="aiHome">The AI's current home data.</param>
    /// <param name="pasture">The current shared pasture data.</param>
    /// <param name="buildings">Dictionary of available building data from the game manager.</param>
    public void UpdateWorld(
        CommonsGameManager.Home playerHome,
        CommonsGameManager.Home aiHome,
        CommonsGameManager.Pasture pasture,
        Dictionary<string, CommonsGameManager.BuildingData> buildings)
    {
        UpdateSheepVisuals(playerSheepRoot, spawnedPlayerSheep, playerHome.sheep, true);
        UpdateSheepVisuals(aiSheepRoot, spawnedAiSheep, aiHome.sheep, false);

        UpdateBuildingVisuals(playerBuildingRoot, playerHome.buildings, playerBuildingObjects, true);
        UpdateBuildingVisuals(aiBuildingRoot, aiHome.buildings, aiBuildingObjects, false);

        if (pastureVisual != null)
        {
            Vector3 scale = pastureVisual.localScale;
            float grassRatio = pasture.maxGrass > 0 ? pasture.grass / pasture.maxGrass : 0f;
            scale.y = Mathf.Lerp(0.2f, 1.2f, pasture.health);
            scale.x = Mathf.Lerp(0.4f, 1.5f, grassRatio);
            scale.z = Mathf.Lerp(0.4f, 1.5f, grassRatio);
            pastureVisual.localScale = scale;
        }
    }

    /// <summary>
    /// Ensures that the correct number of sheep visuals are displayed for a home.
    /// New sheep objects are spawned only when needed, while excess sheep are simply hidden.
    /// </summary>
    /// <param name="root">The parent transform for the sheep objects.</param>
    /// <param name="pool">The stored list of spawned sheep objects.</param>
    /// <param name="targetCount">The number of sheep that should be visible.</param>
    /// <param name="isPlayerSide">Identifies whether the sheep belong to the player or AI for positioning.</param>
    private void UpdateSheepVisuals(Transform root, List<GameObject> pool, int targetCount, bool isPlayerSide)
    {
        if (root == null || sheepMarkerPrefab == null)
            return;

        while (pool.Count < targetCount)
        {
            bool useBlackSheep = ((pool.Count + 1) % 5 == 0);
            GameObject prefabToSpawn = useBlackSheep && blackSheepPrefab != null
                ? blackSheepPrefab
                : sheepMarkerPrefab;

            GameObject obj = Instantiate(prefabToSpawn, root);
            pool.Add(obj);
        }

        for (int i = 0; i < pool.Count; i++)
        {
            bool active = i < targetCount;
            pool[i].SetActive(active);

            if (active)
            {
                pool[i].transform.localPosition = GetSheepLocalPosition(root, i, isPlayerSide);
            }
        }
    }

    /// <summary>
    /// Calculates a sheep's local position near the pasture. Player and AI sheep are offset
    /// to opposite sides so that both herds can be visually distinguished.
    /// </summary>
    /// <param name="root">The parent transform that the final position is relative to.</param>
    /// <param name="index">The sheep's index in the visual pool.</param>
    /// <param name="isPlayerSide">Whether the sheep belongs to the player side.</param>
    /// <returns>A local position for the sheep marker.</returns>
    private Vector3 GetSheepLocalPosition(Transform root, int index, bool isPlayerSide)
    {
        if (pastureVisual == null)
        {
            int fallbackrow = index / 4;
            int fallbackcol = index % 4;
            return new Vector3(fallbackcol * 0.6f, 0f, fallbackrow * 0.6f);
        }

        int row = index / 3;
        int col = index % 3;
        float side = isPlayerSide ? -1f : 1f;

        Vector3 worldPosition = pastureVisual.position + new Vector3(
            side * (1.4f + row * 0.55f),
            0f,
            (col - 1) * 0.85f + row * 0.2f);

        return root.InverseTransformPoint(worldPosition);
    }

    /// <summary>
    /// Synchronises building visuals with the list of buildings owned by a home.
    /// It removes visuals for lost buildings and spawns prefabs for newly constructed ones.
    /// </summary>
    /// <param name="root">The parent transform for the building visuals.</param>
    /// <param name="ownedBuildings">The building names currently owned by the home.</param>
    /// <param name="activeObjects">Dictionary tracking the active building objects in the scene.</param>
    /// <param name="isPlayerSide">Whether these buildings belong to the player side.</param>
    private void UpdateBuildingVisuals(
        Transform root,
        List<string> ownedBuildings,
        Dictionary<string, GameObject> activeObjects,
        bool isPlayerSide)
    {
        if (root == null)
            return;

        List<string> toRemove = new List<string>();
        foreach (var kvp in activeObjects)
        {
            if (!ownedBuildings.Contains(kvp.Key))
            {
                if (kvp.Value != null)
                    Destroy(kvp.Value);
                toRemove.Add(kvp.Key);
            }
        }

        foreach (string key in toRemove)
            activeObjects.Remove(key);

        for (int i = 0; i < ownedBuildings.Count; i++)
        {
            string buildingName = ownedBuildings[i];

            if (!activeObjects.ContainsKey(buildingName))
            {
                GameObject prefab = GetPrefab(buildingName);
                if (prefab != null)
                {
                    GameObject obj = Instantiate(prefab, root);
                    activeObjects[buildingName] = obj;
                }
            }

            if (activeObjects.ContainsKey(buildingName) && activeObjects[buildingName] != null)
            {
                activeObjects[buildingName].transform.localPosition = GetBuildingLocalPosition(i, isPlayerSide);
                activeObjects[buildingName].transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
        }
    }

    /// <summary>
    /// Returns the correct prefab for a building name stored in the game data.
    /// </summary>
    /// <param name="buildingName">The string identifier of the building.</param>
    /// <returns>The matching building prefab, or null if the name is not recognised.</returns>
    private GameObject GetPrefab(string buildingName)
    {
        switch (buildingName)
        {
            case "garden": return gardenPrefab;
            case "fountain": return fountainPrefab;
            case "statue": return statuePrefab;
            case "library": return libraryPrefab;
            default: return null;
        }
    }

    /// <summary>
    /// Calculates local building positions around each home so that constructed buildings
    /// appear in a simple, readable arrangement rather than overlapping each other.
    /// </summary>
    /// <param name="index">The building's index in the owned building list.</param>
    /// <param name="isPlayerSide">Whether the building belongs to the player side.</param>
    /// <returns>A local position for the building prefab.</returns>
    private Vector3 GetBuildingLocalPosition(int index, bool isPlayerSide)
    {
        float sideOffset = isPlayerSide ? -2.2f : 2.2f;
        float x = sideOffset + ((index % 2 == 0) ? -0.4f : 0.4f);
        float z = 1.8f + index * 1.4f;
        return new Vector3(x, 0f, z);
    }
}
