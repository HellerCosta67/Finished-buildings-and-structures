using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Reflection;
using MeshProcess;

public class CombineMeshesEditor : EditorWindow
{
    // =========================================================
    // Фиксированные настройки VHACD
    // =========================================================

    // Максимальное количество convex-частей НА ОДИН исходный mesh.
    private const uint MAX_CONVEX_HULLS = 12;

    // Максимум вершин на один convex hull.
    // С большим запасом укладывается в ограничения Unity PhysX.
    private const uint MAX_VERTICES_PER_HULL = 64;

    // Разрешение VHACD.
    private const uint RESOLUTION = 50000;

    // =========================================================
    // Имя контейнера сгенерированных Collider
    // =========================================================

    private const string GENERATED_ROOT =
        "__GeneratedVHACD";

    // =========================================================
    // MENU
    // =========================================================

    [MenuItem("Tools/Combine Selected Meshes")]
    private static void GenerateColliders()
    {
        GameObject selected =
            Selection.activeGameObject;

        if (selected == null)
        {
            Debug.LogError(
                "Выделите родительский объект здания!"
            );

            return;
        }

        // =====================================================
        // Находим старые СГЕНЕРИРОВАННЫЕ collider'ы
        // =====================================================

        Transform oldGenerated =
            selected.transform.Find(
                GENERATED_ROOT
            );

        if (oldGenerated != null)
        {
            DestroyImmediate(
                oldGenerated.gameObject
            );
        }

        // =====================================================
        // Создаём новый контейнер
        // =====================================================

        GameObject generatedRoot =
            new GameObject(
                GENERATED_ROOT
            );

        generatedRoot.transform.SetParent(
            selected.transform,
            false
        );

        generatedRoot.layer =
            selected.layer;

        Undo.RegisterCreatedObjectUndo(
            generatedRoot,
            "Generate VHACD Colliders"
        );

        // =====================================================
        // Ищем все MeshFilter
        // =====================================================

        MeshFilter[] meshFilters =
            selected.GetComponentsInChildren<MeshFilter>(true);

        List<MeshFilter> validMeshes =
            new List<MeshFilter>();

        foreach (MeshFilter filter in meshFilters)
        {
            if (filter.sharedMesh == null)
                continue;

            // Не обрабатываем старые generated collider'ы.
            if (IsInsideGeneratedRoot(
                filter.transform,
                selected.transform))
            {
                continue;
            }

            validMeshes.Add(
                filter
            );
        }

        if (validMeshes.Count == 0)
        {
            DestroyImmediate(
                generatedRoot
            );

            Debug.LogError(
                "Не найдено ни одного MeshFilter с Mesh!"
            );

            return;
        }

        // =====================================================
        // Общая статистика
        // =====================================================

        int totalSourceTriangles = 0;
        int totalHullTriangles = 0;
        int totalHulls = 0;

        // =====================================================
        // Обрабатываем каждый CubeXX отдельно
        // =====================================================

        for (
            int i = 0;
            i < validMeshes.Count;
            i++
        )
        {
            MeshFilter filter =
                validMeshes[i];

            Mesh sourceMesh =
                filter.sharedMesh;

            int sourceTriangles =
                GetTriangleCount(
                    sourceMesh
                );

            totalSourceTriangles +=
                sourceTriangles;

            EditorUtility.DisplayProgressBar(
                "Creating VHACD Colliders",
                $"Обработка {filter.gameObject.name} " +
                $"({i + 1}/{validMeshes.Count})",
                (float)(i + 1) /
                validMeshes.Count
            );

            // =================================================
            // Создаём временный VHACD компонент
            // =================================================

            GameObject temp =
                new GameObject(
                    "__VHACD_TEMP"
                );

            temp.hideFlags =
                HideFlags.HideAndDontSave;

            VHACD vhacd =
                temp.AddComponent<VHACD>();

            // =================================================
            // Настраиваем параметры через reflection
            //
            // Это позволяет НЕ включать unsafe code.
            // =================================================

            SetVHACDParameters(
                vhacd
            );

            // =================================================
            // Вызываем unsafe метод через Reflection
            // =================================================

            List<Mesh> hullMeshes = null;

            try
            {
                hullMeshes =
                    InvokeGenerateConvexMeshes(
                        vhacd,
                        sourceMesh
                    );
            }
            catch (System.Exception exception)
            {
                Debug.LogError(
                    $"Ошибка VHACD у {filter.gameObject.name}:\n" +
                    exception
                );
            }

            DestroyImmediate(
                temp
            );

            if (
                hullMeshes == null ||
                hullMeshes.Count == 0
            )
            {
                Debug.LogWarning(
                    $"VHACD не создал collider для " +
                    $"{filter.gameObject.name}"
                );

                continue;
            }

            // =================================================
            // Создаём GameObject для каждого Hull
            // =================================================

            for (
                int hullIndex = 0;
                hullIndex < hullMeshes.Count;
                hullIndex++
            )
            {
                Mesh hull =
                    hullMeshes[hullIndex];

                if (
                    hull == null ||
                    hull.vertexCount < 4
                )
                {
                    if (hull != null)
                    {
                        DestroyImmediate(
                            hull
                        );
                    }

                    continue;
                }

                int hullTriangles =
                    GetTriangleCount(
                        hull
                    );

                // =================================================
                // Создаём объект коллайдера
                //
                // ВАЖНО:
                // Он находится внутри конкретного CubeXX.
                // Поэтому его local transform совпадает
                // с исходным MeshFilter.
                // =================================================

                GameObject colliderObject =
                    new GameObject(
                        $"COL_{filter.gameObject.name}_{hullIndex}"
                    );

                colliderObject.transform.SetParent(
                    filter.transform,
                    false
                );

                colliderObject.layer =
                    selected.layer;

                // =================================================
                // MeshCollider
                // =================================================

                MeshCollider collider =
                    colliderObject.AddComponent<
                        MeshCollider
                    >();

                collider.sharedMesh =
                    hull;

                collider.convex =
                    true;

                collider.isTrigger =
                    false;

                // =================================================
                // PhysX Cooking
                // =================================================

                collider.cookingOptions =
                    MeshColliderCookingOptions.CookForFasterSimulation |
                    MeshColliderCookingOptions.EnableMeshCleaning |
                    MeshColliderCookingOptions.WeldColocatedVertices |
                    MeshColliderCookingOptions.UseFastMidphase;

                totalHulls++;
                totalHullTriangles +=
                    hullTriangles;

                Debug.Log(
                    $"VHACD: {filter.gameObject.name} " +
                    $"→ Hull {hullIndex} | " +
                    $"{hull.vertexCount} vertices | " +
                    $"{hullTriangles} triangles"
                );
            }
        }

        EditorUtility.ClearProgressBar();

        // =====================================================
        // Статистика
        // =====================================================

        float reduction = 0f;

        if (
            totalSourceTriangles > 0
        )
        {
            reduction =
                100f -
                (
                    (float)totalHullTriangles /
                    totalSourceTriangles *
                    100f
                );
        }

        Debug.Log(
            "========================================\n" +
            $"✓ VHACD COLLIDERS ГОТОВЫ\n" +
            "========================================\n" +
            $"Здание: {selected.name}\n" +
            $"Исходных Mesh: {validMeshes.Count}\n" +
            $"Создано Hull: {totalHulls}\n" +
            $"Исходных треугольников: {totalSourceTriangles}\n" +
            $"Collider треугольников: {totalHullTriangles}\n" +
            $"Уменьшение: {reduction:F1}%\n" +
            $"Convex: ON\n" +
            "========================================"
        );

        EditorUtility.SetDirty(
            selected
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    // =========================================================
    // Вызов VHACD через Reflection
    //
    // Убирает необходимость /unsafe
    // =========================================================

    private static List<Mesh> InvokeGenerateConvexMeshes(
        VHACD vhacd,
        Mesh mesh
    )
    {
        MethodInfo method =
            typeof(VHACD).GetMethod(
                "GenerateConvexMeshes",
                BindingFlags.Instance |
                BindingFlags.Public
            );

        if (method == null)
        {
            throw new System.Exception(
                "Не найден метод VHACD.GenerateConvexMeshes()."
            );
        }

        object result =
            method.Invoke(
                vhacd,
                new object[] { mesh }
            );

        return result as List<Mesh>;
    }

    // =========================================================
    // Настройка VHACD через Reflection
    // =========================================================

    private static void SetVHACDParameters(
        VHACD vhacd
    )
    {
        // Получаем поле m_parameters.
        FieldInfo parametersField =
            typeof(VHACD).GetField(
                "m_parameters",
                BindingFlags.Instance |
                BindingFlags.Public
            );

        if (parametersField == null)
        {
            Debug.LogWarning(
                "Не удалось найти VHACD m_parameters. " +
                "Будут использованы параметры пакета по умолчанию."
            );

            return;
        }

        object parameters =
            parametersField.GetValue(
                vhacd
            );

        System.Type parametersType =
            parameters.GetType();

        // -----------------------------------------------------
        // Resolution
        // -----------------------------------------------------

        SetField(
            parametersType,
            ref parameters,
            "m_resolution",
            RESOLUTION
        );

        // -----------------------------------------------------
        // Max vertices per hull
        // -----------------------------------------------------

        SetField(
            parametersType,
            ref parameters,
            "m_maxNumVerticesPerCH",
            MAX_VERTICES_PER_HULL
        );

        // -----------------------------------------------------
        // Max number of hulls
        // -----------------------------------------------------

        SetField(
            parametersType,
            ref parameters,
            "m_maxConvexHulls",
            MAX_CONVEX_HULLS
        );

        // -----------------------------------------------------
        // Используем voxel mode
        // -----------------------------------------------------

        SetField(
            parametersType,
            ref parameters,
            "m_mode",
            (uint)0
        );

        // -----------------------------------------------------
        // Projection обратно на исходную поверхность
        // -----------------------------------------------------

        SetField(
            parametersType,
            ref parameters,
            "m_projectHullVertices",
            true
        );

        // -----------------------------------------------------
        // Сохраняем обратно struct
        // -----------------------------------------------------

        parametersField.SetValue(
            vhacd,
            parameters
        );
    }

    // =========================================================
    // Установка поля структуры через Reflection
    // =========================================================

    private static void SetField(
        System.Type type,
        ref object target,
        string fieldName,
        object value
    )
    {
        FieldInfo field =
            type.GetField(
                fieldName,
                BindingFlags.Instance |
                BindingFlags.Public
            );

        if (field == null)
            return;

        if (
            field.FieldType == typeof(uint) &&
            value is int
        )
        {
            value =
                (uint)(int)value;
        }

        field.SetValue(
            target,
            value
        );
    }

    // =========================================================
    // Проверка, находится ли объект
    // внутри нашего generated root
    // =========================================================

    private static bool IsInsideGeneratedRoot(
        Transform current,
        Transform root
    )
    {
        Transform t =
            current;

        while (
            t != null &&
            t != root
        )
        {
            if (
                t.name ==
                GENERATED_ROOT
            )
            {
                return true;
            }

            t =
                t.parent;
        }

        return false;
    }

    // =========================================================
    // Подсчёт треугольников
    // =========================================================

    private static int GetTriangleCount(
        Mesh mesh
    )
    {
        if (mesh == null)
            return 0;

        int count = 0;

        for (
            int i = 0;
            i < mesh.subMeshCount;
            i++
        )
        {
            if (
                mesh.GetTopology(i) ==
                MeshTopology.Triangles
            )
            {
                count +=
                    (int)mesh.GetIndexCount(i) /
                    3;
            }
        }

        return count;
    }
}