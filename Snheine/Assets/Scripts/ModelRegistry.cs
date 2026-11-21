using System.Collections.Generic;
using UnityEngine;

public class ModelRegistry : MonoBehaviour
{
    // Сами префабы (для спавна)
    public List<GameObject> buildingPrefabs = new List<GameObject>();

    // Красивые имена (для текста на кнопках)
    public List<string> buildingNames = new List<string>();

    public GameObject GetPrefab(int index)
    {
        if (index >= 0 && index < buildingPrefabs.Count)
            return buildingPrefabs[index];
        return null;
    }

    public string GetName(int index)
    {
        // Если для этого индекса есть красивое имя — возвращаем его
        if (index >= 0 && index < buildingNames.Count)
            return buildingNames[index];

        // Если красивого имени нет — возвращаем имя самого префаба
        if (index >= 0 && index < buildingPrefabs.Count && buildingPrefabs[index] != null)
            return buildingPrefabs[index].name;

        return "Unknown";
    }
}
