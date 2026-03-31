using System.Collections.Generic;
using UnityEngine;

public class SimpleWorldView : MonoBehaviour
{
    [Header("Scene References")]
    public Transform playerHomeRoot;
    public Transform aiHomeRoot;
    public Transform pastureVisual;

    [Header("Sheep")]
    public GameObject sheepMarkerPrefab;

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
        UpdateSheepVisuals(playerHomeRoot, spawnedPlayerSheep, playerHome.sheep);
        UpdateSheepVisuals(aiHomeRoot, spawnedAiSheep, aiHome.sheep);

        UpdateBuildingVisuals(playerHomeRoot, playerHome.buildings, playerBuildingObjects, true);
        UpdateBuildingVisuals(aiHomeRoot, aiHome.buildings, aiBuildingObjects, false);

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

    private void UpdateSheepVisuals(Transform root, List<GameObject> pool, int targetCount)
    {
        if (root == null || sheepMarkerPrefab == null)
            return;

        while (pool.Count < targetCount)
        {
            GameObject obj = Instantiate(sheepMarkerPrefab, root);
            pool.Add(obj);
        }

        for (int i = 0; i < pool.Count; i++)
        {
            bool active = i < targetCount;
            pool[i].SetActive(active);

            if (active)
            {
                int row = i / 4;
                int col = i % 4;
                pool[i].transform.localPosition = new Vector3(col * 0.6f, 0f, row * 0.6f);
            }
        }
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
                activeObjects[buildingName].transform.localRotation = Quaternion.identity;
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
        float sideOffset = isPlayerSide ? -1.6f : 1.6f;
        float x = sideOffset;
        float z = index * 0.9f;
        return new Vector3(x, 0f, z);
    }
}