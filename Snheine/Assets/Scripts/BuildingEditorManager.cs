
using UnityEngine;
using UnityEngine.Events;

public class BuildingEditorManager : MonoBehaviour
{
    [Header("Ссылки")]
    public ModelRegistry registry;
    public Transform previewPoint;
    public BuildingPreviewRotator previewRotator;

    [Header("События (для связи интерфейса)")]
    public UnityEvent onEditOpened;
    public UnityEvent onEditSaved;
    public UnityEvent onEditCancelled;

    private GameObject currentDraft;
    private int currentIndex = -1;
    private ModularBuildingConfig currentConfig;
    private bool sessionActive;

    private Transform templatesRoot;

    public int LastSavedIndex { get; private set; } = -1;

    public ModularBuildingConfig CurrentConfig => currentConfig;
    public bool IsSessionActive => sessionActive;

    public bool BeginEdit(int prefabIndex)
    {
        CancelEdit();

        if (registry == null)
        {
            Debug.LogError("[BuildingEditor] registry не назначен");
            return false;
        }

        GameObject prefab = registry.GetPrefab(prefabIndex);
        if (prefab == null)
        {
            Debug.LogError("[BuildingEditor] Нет префаба для индекса " + prefabIndex);
            return false;
        }

        // --- ТОЛЬКО СПАВН В ПАПКУ BuildingPreviewPoint ---
        Transform parent = null;
        Canvas[] allCanvases = FindObjectsOfType<Canvas>(true); // true = ищем даже выключенные
        foreach (Canvas c in allCanvases)
        {
            if (c.name == "Canvas_redakt")
            {
                Transform point = c.transform.Find("BuildingPreviewPoint");
                if (point != null) parent = point;
                else parent = c.transform;
                break;
            }
        }

        if (parent != null)
        {
            currentDraft = Instantiate(prefab, parent, false); // false = спавн сразу в папку
        }
        else
        {
            Transform pt = previewPoint != null ? previewPoint : transform;
            currentDraft = Instantiate(prefab, pt.position, pt.rotation);
        }

        currentDraft.name = prefab.name + "_Draft";
        currentDraft.SetActive(true);

        if (previewRotator != null)
            previewRotator.Setup(currentDraft);

        currentConfig = currentDraft.GetComponent<ModularBuildingConfig>();
        if (currentConfig == null)
        {
            Debug.LogError("[BuildingEditor] У префаба " + prefab.name +
                           " нет компонента ModularBuildingConfig");
            Destroy(currentDraft);
            currentDraft = null;
            return false;
        }

        currentIndex = prefabIndex;
        sessionActive = true;

        onEditOpened?.Invoke();
        return true;
    }

    public void IncrementFloors()
    {
        if (sessionActive && currentConfig != null) currentConfig.IncrementFloors();
    }

    public void DecrementFloors()
    {
        if (sessionActive && currentConfig != null) currentConfig.DecrementFloors();
    }

    public void NextFinish()
    {
        if (sessionActive && currentConfig != null) currentConfig.NextFinish();
    }

    public void PrevFinish()
    {
        if (sessionActive && currentConfig != null) currentConfig.PrevFinish();
    }

    public void SaveEdit()
    {
        if (!sessionActive || currentDraft == null || currentConfig == null)
        {
            Debug.LogWarning("[BuildingEditor] Нет активной сессии редактирования");
            return;
        }

        currentConfig.PrepareAsCatalogTemplate();

        GameObject template = Instantiate(currentDraft);
        template.name = currentDraft.name.Replace("_Draft", "") + "_Template";
        template.transform.SetParent(GetOrCreateTemplatesRoot(), false);
        template.transform.localPosition = Vector3.zero;
        template.transform.localRotation = Quaternion.identity;
        template.transform.localScale = Vector3.one;
        template.SetActive(false);

        if (currentIndex >= 0 && currentIndex < registry.buildingPrefabs.Count)
            registry.buildingPrefabs[currentIndex] = template;
        else
            registry.buildingPrefabs.Add(template);

        LastSavedIndex = currentIndex;

        Debug.Log($"[BuildingEditor] Сохранено #{currentIndex}: " +
                  $"этажей={currentConfig.CurrentFloorCount}, " +
                  $"отделка={currentConfig.CurrentFinishIndex}");

        Destroy(currentDraft);

        currentDraft = null;
        currentConfig = null;
        currentIndex = -1;
        sessionActive = false;

        onEditSaved?.Invoke();
    }

    public void CancelEdit()
    {
        if (currentDraft != null) Destroy(currentDraft);
        currentDraft = null;
        currentConfig = null;
        currentIndex = -1;

        bool was = sessionActive;
        sessionActive = false;

        if (was) onEditCancelled?.Invoke();
    }

    private Transform GetOrCreateTemplatesRoot()
    {
        if (templatesRoot != null) return templatesRoot;

        GameObject go = new GameObject("_BuildingTemplates");
        go.transform.position = new Vector3(0f, -10000f, 0f);
        templatesRoot = go.transform;
        return templatesRoot;
    }
}