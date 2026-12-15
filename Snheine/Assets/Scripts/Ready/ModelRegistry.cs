using System.Collections.Generic;
using UnityEngine;

public class ModelRegistry : MonoBehaviour
{
    [Header("Building Assets")]
    public List<GameObject> buildingPrefabs = new List<GameObject>();
    public List<string> buildingNames = new List<string>();

    public GameObject GetPrefab(int index)
    {
        if (IsValidPrefabIndex(index))
        {
            return buildingPrefabs[index];
        }

        return null;
    }

    public string GetName(int index)
    {
        if (index >= 0 && index < buildingNames.Count && !string.IsNullOrEmpty(buildingNames[index]))
        {
            return buildingNames[index];
        }

        if (IsValidPrefabIndex(index) && buildingPrefabs[index] != null)
        {
            return buildingPrefabs[index].name;
        }

        return "Unknown";
    }

    private bool IsValidPrefabIndex(int index)
    {
        return index >= 0 && index < buildingPrefabs.Count;
    }
}