using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using UnityEngine.Rendering;

public class CombineMeshesEditor : EditorWindow
{
    private const string DefaultMeshFolder = "Assets/CombinedMeshes";

    [MenuItem("Tools/Combine Selected Meshes")]
    static void CombineSelected()
    {
        GameObject selected = Selection.activeGameObject;

        if (selected == null)
        {
            Debug.LogError("Выделите родительский объект префаба!");
            return;
        }

        CombineMeshesFor(selected, DefaultMeshFolder);
    }

    /// <summary>
    /// Публичная логика объединения. Возвращает созданный/обновлённый Mesh.
    /// </summary>
    public static Mesh CombineMeshesFor(GameObject selected, string meshFolder = DefaultMeshFolder)
    {
        if (selected == null)
        {
            Debug.LogError("selected == null");
            return null;
        }

        EnsureFolderExists(meshFolder);

        List<CombineInstance> combine = new List<CombineInstance>();
        List<string> foundMeshes = new List<string>();

        MeshFilter[] meshFilters = selected.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter filter in meshFilters)
        {
            if (filter.sharedMesh != null)
            {
                AddMesh(filter.sharedMesh, filter.transform, selected.transform, combine);
                foundMeshes.Add(
                    $"MeshFilter: {filter.gameObject.name} " +
                    $"(меш: {filter.sharedMesh.name}, вершин: {filter.sharedMesh.vertexCount})");
            }
            else
            {
                Debug.LogWarning($"MeshFilter у {filter.gameObject.name} не имеет меша!");
            }
        }

        SkinnedMeshRenderer[] skinnedRenderers =
            selected.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (SkinnedMeshRenderer renderer in skinnedRenderers)
        {
            if (renderer.sharedMesh != null)
            {
                AddMesh(renderer.sharedMesh, renderer.transform, selected.transform, combine);
                foundMeshes.Add(
                    $"SkinnedMeshRenderer: {renderer.gameObject.name} " +
                    $"(меш: {renderer.sharedMesh.name}, вершин: {renderer.sharedMesh.vertexCount})");
            }
            else
            {
                Debug.LogWarning($"SkinnedMeshRenderer у {renderer.gameObject.name} не имеет меша!");
            }
        }

        Debug.Log($"Найдено {foundMeshes.Count} мешей:\n" + string.Join("\n", foundMeshes));

        if (combine.Count == 0)
        {
            Debug.LogError("Не найдено ни одного меша для объединения!");
            return null;
        }

        Mesh newCombinedMesh = new Mesh();
        newCombinedMesh.indexFormat = IndexFormat.UInt32;
        newCombinedMesh.CombineMeshes(combine.ToArray(), true, true);
        newCombinedMesh.name = selected.name + "_ColliderMesh";

        string assetPath = meshFolder + "/" + selected.name + "_ColliderMesh.asset";
        Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);

        Mesh combinedMesh;

        if (existingMesh != null)
        {
            EditorUtility.CopySerialized(newCombinedMesh, existingMesh);
            DestroyImmediate(newCombinedMesh);
            combinedMesh = existingMesh;
            EditorUtility.SetDirty(combinedMesh);
        }
        else
        {
            AssetDatabase.CreateAsset(newCombinedMesh, assetPath);
            combinedMesh = newCombinedMesh;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        MeshCollider collider = selected.GetComponent<MeshCollider>();
        if (collider == null) collider = selected.AddComponent<MeshCollider>();

        collider.sharedMesh = null;
        collider.sharedMesh = combinedMesh;

        Collider[] childColliders = selected.GetComponentsInChildren<Collider>(true);
        foreach (Collider c in childColliders)
        {
            if (c.gameObject != selected) DestroyImmediate(c);
        }

        EditorUtility.SetDirty(selected);

        Debug.Log(
            $"Объединённый Mesh сохранён:\n{assetPath}\n" +
            $"Мешей объединено: {combine.Count}\nВершин: {combinedMesh.vertexCount}");

        return combinedMesh;
    }

    static void AddMesh(Mesh mesh, Transform childTransform, Transform parentTransform,
        List<CombineInstance> combine)
    {
        CombineInstance ci = new CombineInstance();
        ci.mesh = mesh;
        ci.transform = parentTransform.worldToLocalMatrix * childTransform.localToWorldMatrix;
        combine.Add(ci);
    }

    static void EnsureFolderExists(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string[] parts = folder.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}