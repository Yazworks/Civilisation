using System.Collections.Generic;
using UnityEngine;

public class SimpleWorldView : MonoBehaviour
{
    [Header("Scene References")]
    public Transform playerHomeRoot;
    public Transform aiHomeRoot;
    public Transform pastureVisual;
    public Transform playerSheepRoot;
    public Transform aiSheepRoot;
    public Transform playerBuildingRoot;
    public Transform aiBuildingRoot;


    [Header("Sheep")]
    public GameObject sheepMarkerPrefab;
    public GameObject blackSheepPrefab;

    [Header("Building Prefabs")]
    public GameObject gardenPrefab;
    public GameObject fountainPrefab;
    public GameObject statuePrefab;
    public GameObject libraryPrefab;

    private readonly List<GameObject> spawnedPlayerSheep = new List<GameObject>();
    private readonly List<GameObject> spawnedAiSheep = new List<GameObject>();

    private readonly Dictionary<string, GameObject> playerBuildingObjects = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, GameObject> aiBuildingObjects = new Dictionary<string, GameObject>();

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

    private Vector3 GetBuildingLocalPosition(int index, bool isPlayerSide)
    {
        float sideOffset = isPlayerSide ? -2.2f : 2.2f;
        float x = sideOffset + ((index % 2 == 0) ? -0.4f : 0.4f);
        float z = 1.8f + index * 1.4f;
        return new Vector3(x, 0f, z);
    }
}
