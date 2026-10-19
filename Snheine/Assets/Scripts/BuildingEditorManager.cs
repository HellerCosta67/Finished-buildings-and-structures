using UnityEngine;
using UnityEngine.Events;

public class BuildingEditorManager : MonoBehaviour
{
    [Header("Ссылки")]
    public ModelRegistry registry;
    public Transform previewPoint;

    [Header("События (для открытия канвасов)")]
    public UnityEvent onEditOpened;
    public UnityEvent onEditSaved;
    public UnityEvent onEditCancelled;

    private GameObject currentDraft;
    private int currentIndex = -1;
    private ModularBuildingConfig currentConfig;
    private bool sessionActive;

    // Контейнер для сохранённых шаблонов — далеко внизу сцены и выключен.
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
            Debug.LogError("[BuildingEditor] нет префаба под индексом " + prefabIndex);
            return false;
        }

        Transform pt = previewPoint != null ? previewPoint : transform;
        currentDraft = Instantiate(prefab, pt.position, pt.rotation);
        currentDraft.name = prefab.name + "_Draft";
        currentDraft.SetActive(true);

        currentConfig = currentDraft.GetComponent<ModularBuildingConfig>();
        if (currentConfig == null)
        {
            Debug.LogError("[BuildingEditor] у префаба " + prefab.name +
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
            Debug.LogWarning("[BuildingEditor] нет активной сессии редактирования");
            return;
        }

        // 1. Фиксируем числа в конфиге (для следующего Instantiate).
        currentConfig.PrepareAsCatalogTemplate();

        // 2. Создаём невидимую копию для реестра.
        GameObject template = Instantiate(currentDraft);
        template.name = currentDraft.name.Replace("_Draft", "") + "_Template";
        template.transform.SetParent(GetOrCreateTemplatesRoot(), false);
        template.transform.localPosition = Vector3.zero;
        template.transform.localRotation = Quaternion.identity;
        template.transform.localScale = Vector3.one;
        template.SetActive(false);

        // 3. Кладём копию в реестр.
        if (currentIndex >= 0 && currentIndex < registry.buildingPrefabs.Count)
            registry.buildingPrefabs[currentIndex] = template;
        else
            registry.buildingPrefabs.Add(template);

        LastSavedIndex = currentIndex;

        Debug.Log($"[BuildingEditor] сохранено #{currentIndex}: " +
                  $"этажей={currentConfig.CurrentFloorCount}, " +
                  $"отделка={currentConfig.CurrentFinishIndex}");

        // 4. Уничтожаем видимый черновик.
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

    /// <summary>
    /// Возвращает (или создаёт) скрытый корень для сохранённых шаблонов.
    /// Живёт далеко внизу сцены, чтобы не мешать визуально.
    /// </summary>
    private Transform GetOrCreateTemplatesRoot()
    {
        if (templatesRoot != null) return templatesRoot;

        GameObject go = new GameObject("_BuildingTemplates");
        go.transform.position = new Vector3(0f, -10000f, 0f);
        templatesRoot = go.transform;
        return templatesRoot;
    }
}