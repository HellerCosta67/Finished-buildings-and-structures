using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SyncButtonNames : MonoBehaviour
{
    public ModelRegistry registry;
    public List<GameObject> buttons = new List<GameObject>();

    void Start()
    {
        if (registry == null)
        {
            Debug.LogError("[SyncButtonNames] Не назначен ModelRegistry!");
            return;
        }

        for (int i = 0; i < buttons.Count; i++)
        {
            if (i >= registry.buildingPrefabs.Count)
            {
                Debug.LogWarning($"[SyncButtonNames] Для кнопки {i} нет префаба в реестре.");
                continue;
            }

            GameObject btnObj = buttons[i];
            if (btnObj == null) continue;

            TextMeshProUGUI tmp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
            Text legacy = btnObj.GetComponentInChildren<Text>();

            // Берём красивое имя через GetName — оно само решит, откуда брать
            string finalText = registry.GetName(i);

            if (tmp != null)
                tmp.text = finalText;
            else if (legacy != null)
                legacy.text = finalText;
            else
                Debug.LogWarning($"[SyncButtonNames] В кнопке {btnObj.name} не найден компонент Text или TextMeshProUGUI");
        }
    }
}
