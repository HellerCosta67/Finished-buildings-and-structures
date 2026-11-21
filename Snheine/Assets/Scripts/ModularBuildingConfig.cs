using System.Collections.Generic;
using UnityEngine;

public class ModularBuildingConfig : MonoBehaviour
{
    [Header("Основные части здания")]

    [Tooltip("Неизменяемый первый этаж")]
    [SerializeField]
    private GameObject baseFloor;

    [Tooltip("Контейнер дополнительных этажей")]
    [SerializeField]
    private Transform floorModulesRoot;

    [Tooltip("Дополнительные этажи в порядке снизу вверх")]
    [SerializeField]
    private GameObject[] floorModules;

    [Tooltip("Неизменяемая крыша, перемещаемая по вертикали. " +
             "В префабе должна стоять НАД последним модулем (на высоте MaxFloorCount этажей).")]
    [SerializeField]
    private Transform roof;


    [Header("Настройки этажности")]

    [Tooltip("Высота одного этажа в локальных единицах")]
    [Min(0.01f)]
    public float floorHeight = 3f;

    [Tooltip("Локальная позиция второго этажа (первого модуля из floorModules)")]
    public Vector3 firstAdditionalFloorPosition =
        new Vector3(0f, 3f, 0f);

    [Tooltip("Начальное количество этажей (включая BaseFloor)")]
    [Min(1)]
    [SerializeField]
    private int initialFloorCount = 1;


    [Header("Настройки отделки")]

    [Tooltip("Материалы, доступные для этого здания")]
    public Material[] availableFinishes;

    [Tooltip("Объекты, которым разрешено менять отделку")]
    public Renderer[] finishRenderers;

    [Tooltip("-1 — заменить все слоты. Иначе заменить только указанный слот")]
    public int finishMaterialSlot = -1;

    [Tooltip("Начальный индекс материала")]
    [SerializeField]
    private int initialFinishIndex = 0;


    [Header("Состояние (не редактировать вручную)")]

    [SerializeField]
    private Vector3 roofOneFloorPosition;

    [SerializeField]
    private bool roofPositionCaptured;

    public int CurrentFloorCount { get; private set; } = 1;

    public int CurrentFinishIndex { get; private set; } = -1;

    public int MinFloorCount => 1;

    public int MaxFloorCount =>
        1 + (floorModules == null ? 0 : floorModules.Length);

    // Удобные свойства для UI
    public bool CanIncreaseFloors => CurrentFloorCount < MaxFloorCount;
    public bool CanDecreaseFloors => CurrentFloorCount > MinFloorCount;
    public int FinishCount => availableFinishes != null ? availableFinishes.Length : 0;


    private bool initialized;


    private void Awake()
    {
        Initialize();
    }


    private void Initialize()
    {
        if (initialized)
            return;

        initialized = true;

        // ---- Захват позиции крыши для 1 этажа ----
        // В префабе крыша стоит над ВСЕМИ модулями, т.е. соответствует
        // MaxFloorCount этажам. Чтобы получить позицию «для 1 этажа»,
        // нужно отнять (MaxFloorCount - 1) * floorHeight.
        if (!roofPositionCaptured && roof != null)
        {
            int maxFloors = 1 + (floorModules != null ? floorModules.Length : 0);
            roofOneFloorPosition = roof.localPosition
                - Vector3.up * ((maxFloors - 1) * floorHeight);
            roofPositionCaptured = true;
        }

        // Базовый этаж всегда включён.
        if (baseFloor != null)
            baseFloor.SetActive(true);

        // Привязываем модули к контейнеру (на случай, если они лежат не там).
        if (floorModules != null && floorModulesRoot != null)
        {
            foreach (GameObject module in floorModules)
            {
                if (module != null)
                    module.transform.SetParent(floorModulesRoot, false);
            }
        }

        // Применяем начальную этажность.
        ApplyFloorCount(
            Mathf.Clamp(initialFloorCount, MinFloorCount, MaxFloorCount)
        );

        // Применяем начальную отделку.
        if (availableFinishes != null &&
            initialFinishIndex >= 0 &&
            initialFinishIndex < availableFinishes.Length &&
            availableFinishes[initialFinishIndex] != null)
        {
            ApplyFinish(initialFinishIndex);
        }
    }


    /// <summary>
    /// Устанавливает количество этажей (включая BaseFloor).
    /// </summary>
    public void ApplyFloorCount(int floorCount)
    {
        EnsureInitialized();

        floorCount = Mathf.Clamp(floorCount, MinFloorCount, MaxFloorCount);
        CurrentFloorCount = floorCount;

        if (baseFloor != null)
            baseFloor.SetActive(true);

        // Включаем/выключаем модули и расставляем их по Y.
        if (floorModules != null)
        {
            for (int i = 0; i < floorModules.Length; i++)
            {
                GameObject module = floorModules[i];
                if (module == null) continue;

                if (floorModulesRoot != null &&
                    module.transform.parent != floorModulesRoot)
                {
                    module.transform.SetParent(floorModulesRoot, false);
                }

                // Индекс 0 = второй этаж.
                module.transform.localPosition =
                    firstAdditionalFloorPosition +
                    Vector3.up * (i * floorHeight);

                module.SetActive(i < floorCount - 1);
            }
        }

        // Крыша над последним активным этажом.
        if (roof != null)
        {
            if (!roofPositionCaptured)
            {
                int maxFloors = 1 + (floorModules != null ? floorModules.Length : 0);
                roofOneFloorPosition = roof.localPosition
                    - Vector3.up * ((maxFloors - 1) * floorHeight);
                roofPositionCaptured = true;
            }

            roof.localPosition = roofOneFloorPosition
                + Vector3.up * ((floorCount - 1) * floorHeight);

            roof.gameObject.SetActive(true);
        }
    }


    /// <summary>
    /// Применяет материал отделки по индексу.
    /// </summary>
    public void ApplyFinish(int finishIndex)
    {
        EnsureInitialized();

        if (availableFinishes == null ||
            finishIndex < 0 ||
            finishIndex >= availableFinishes.Length)
        {
            Debug.LogWarning(
                "[ModularBuildingConfig] Неверный индекс отделки.", this);
            return;
        }

        Material selectedMaterial = availableFinishes[finishIndex];
        if (selectedMaterial == null)
        {
            Debug.LogWarning(
                "[ModularBuildingConfig] Материал не назначен.", this);
            return;
        }

        if (finishRenderers == null || finishRenderers.Length == 0)
        {
            Debug.LogWarning(
                "[ModularBuildingConfig] Не назначены Renderer отделки.", this);
            return;
        }

        foreach (Renderer target in finishRenderers)
        {
            if (target == null) continue;

            Material[] materials = target.sharedMaterials;

            if (finishMaterialSlot == -1)
            {
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = selectedMaterial;
            }
            else if (finishMaterialSlot >= 0 &&
                     finishMaterialSlot < materials.Length)
            {
                materials[finishMaterialSlot] = selectedMaterial;
            }
            else
            {
                Debug.LogWarning(
                    "[ModularBuildingConfig] Индекс слота материала " +
                    "выходит за пределы массива у объекта " + target.name,
                    target);
                continue;
            }

            target.sharedMaterials = materials;
        }

        CurrentFinishIndex = finishIndex;
    }


    // ---------- Хелперы для UI (третий канвас) ----------

    public void IncrementFloors() => ApplyFloorCount(CurrentFloorCount + 1);

    public void DecrementFloors() => ApplyFloorCount(CurrentFloorCount - 1);

    public void NextFinish()
    {
        int n = FinishCount;
        if (n == 0) return;
        ApplyFinish((CurrentFinishIndex + 1) % n);
    }

    public void PrevFinish()
    {
        int n = FinishCount;
        if (n == 0) return;
        ApplyFinish((CurrentFinishIndex - 1 + n) % n);
    }


    // ---------- Коллайдер ----------

    /// <summary>
    /// Пересобирает единый MeshCollider по всем АКТИВНЫМ MeshFilter.
    /// Вызывать перед PrepareAsCatalogTemplate() при сохранении.
    /// Неактивные этажи в комбайн не попадают.
    /// </summary>
    public void RebuildCollider()
    {
        var oldMC = GetComponent<MeshCollider>();
        if (oldMC != null) DestroyImmediate(oldMC);

        foreach (var c in GetComponentsInChildren<Collider>(true))
            if (c.gameObject != gameObject) DestroyImmediate(c);

        var filters = GetComponentsInChildren<MeshFilter>(true);
        var combine = new List<CombineInstance>();

        foreach (var f in filters)
        {
            if (f.sharedMesh == null) continue;
            if (!f.gameObject.activeInHierarchy) continue;

            combine.Add(new CombineInstance
            {
                mesh = f.sharedMesh,
                transform = transform.worldToLocalMatrix * f.transform.localToWorldMatrix
            });
        }

        if (combine.Count == 0) return;

        var combined = new Mesh
        {
            name = gameObject.name + "_Collider",
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
        };
        combined.CombineMeshes(combine.ToArray(), true, true);

        var mc = gameObject.AddComponent<MeshCollider>();
        mc.sharedMesh = combined;
        mc.convex = true;
    }


    // ---------- Сохранение в каталог ----------

    /// <summary>
    /// Фиксирует текущие настройки как начальные для следующих Instantiate.
    /// Вызывается при сохранении в каталоге.
    /// </summary>
    public void PrepareAsCatalogTemplate()
    {
        EnsureInitialized();

        initialFloorCount = CurrentFloorCount;
        initialFinishIndex = CurrentFinishIndex;
    }


    private void EnsureInitialized()
    {
        if (!initialized)
            Initialize();
    }


#if UNITY_EDITOR
    // Позволяет видеть перестроение этажей прямо в инспекторе,
    // не запуская Play Mode. Работает только в редакторе.
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        if (!initialized) return;
        ApplyFloorCount(CurrentFloorCount);
    }
#endif
}