using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SyncButtonNames : MonoBehaviour
{
    [Header("References")]
    public ModelRegistry registry;
    public List<GameObject> buttons = new List<GameObject>();

    private void Start()
    {
        if (registry == null)
        {
            Debug.LogError("[SyncButtonNames] ModelRegistry is not assigned.");
            return;
        }

        for (int i = 0; i < buttons.Count; i++)
        {
            if (i >= registry.buildingPrefabs.Count)
            {
                Debug.LogWarning($"[SyncButtonNames] No prefab in registry for button index {i}.");
                continue;
            }

            UpdateButtonLabel(buttons[i], i);
        }
    }

    private void UpdateButtonLabel(GameObject buttonObject, int index)
    {
        if (buttonObject == null)
        {
            return;
        }

        string labelText = registry.GetName(index);
        TextMeshProUGUI tmpText = buttonObject.GetComponentInChildren<TextMeshProUGUI>();
        if (tmpText != null)
        {
            tmpText.text = labelText;
            return;
        }

        Text legacyText = buttonObject.GetComponentInChildren<Text>();
        if (legacyText != null)
        {
            legacyText.text = labelText;
            return;
        }

        Debug.LogWarning($"[SyncButtonNames] Neither Text nor TextMeshProUGUI found in button {buttonObject.name}.");
    }
}