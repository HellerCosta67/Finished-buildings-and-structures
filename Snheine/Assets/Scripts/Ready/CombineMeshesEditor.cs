using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public class CombineMeshesEditor : EditorWindow
{
    private const string MeshFolder = "Assets/CombinedMeshes";

    [MenuItem("Tools/Combine Selected Meshes")]
    private static void CombineSelected()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            Debug.LogError("[CombineMeshesEditor] Select a parent prefab or scene object.");
            return;
        }

        EnsureFolderExists();

        List<CombineInstance> combineInstances = new List<CombineInstance>();
        List<string> foundMeshes = new List<string>();

        CollectMeshFilters(selected.transform, combineInstances, foundMeshes);
        CollectSkinnedMeshes(selected.transform, combineInstances, foundMeshes);

        Debug.Log(
            $"Found {foundMeshes.Count} meshes:\n" +
            string.Join("\n", foundMeshes)
        );

        if (combineInstances.Count == 0)
        {
            Debug.LogError("[CombineMeshesEditor] No meshes found to combine.");
            return;
        }

        Mesh newCombinedMesh = new Mesh
        {
            indexFormat = IndexFormat.UInt32,
            name = selected.name + "_ColliderMesh"
        };
        newCombinedMesh.CombineMeshes(combineInstances.ToArray(), true, true);

        string assetPath = Path.Combine(MeshFolder, selected.name + "_ColliderMesh.asset").Replace("\\", "/");
        Mesh combinedMesh = SaveOrUpdateMeshAsset(newCombinedMesh, assetPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        ApplyCombinedCollider(selected, combinedMesh);
        EditorUtility.SetDirty(selected);

        Debug.Log(
            $"Combined Mesh saved:\n" +
            $"{assetPath}\n" +
            $"Meshes combined: {combineInstances.Count}\n" +
            $"Vertices: {combinedMesh.vertexCount}"
        );
    }

    private static void CollectMeshFilters(
        Transform rootTransform,
        List<CombineInstance> combineInstances,
        List<string> foundMeshes)
    {
        MeshFilter[] meshFilters = rootTransform.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter filter in meshFilters)
        {
            if (filter.sharedMesh != null)
            {
                AddMeshInstance(filter.sharedMesh, filter.transform, rootTransform, combineInstances);
                foundMeshes.Add(
                    $"MeshFilter: {filter.gameObject.name} " +
                    $"(mesh: {filter.sharedMesh.name}, " +
                    $"vertices: {filter.sharedMesh.vertexCount})"
                );
            }
            else
            {
                Debug.LogWarning($"[CombineMeshesEditor] MeshFilter on {filter.gameObject.name} has no mesh.");
            }
        }
    }

    private static void CollectSkinnedMeshes(
        Transform rootTransform,
        List<CombineInstance> combineInstances,
        List<string> foundMeshes)
    {
        SkinnedMeshRenderer[] skinnedRenderers = rootTransform.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (SkinnedMeshRenderer renderer in skinnedRenderers)
        {
            if (renderer.sharedMesh != null)
            {
                AddMeshInstance(renderer.sharedMesh, renderer.transform, rootTransform, combineInstances);
                foundMeshes.Add(
                    $"SkinnedMeshRenderer: {renderer.gameObject.name} " +
                    $"(mesh: {renderer.sharedMesh.name}, " +
                    $"vertices: {renderer.sharedMesh.vertexCount})"
                );
            }
            else
            {
                Debug.LogWarning($"[CombineMeshesEditor] SkinnedMeshRenderer on {renderer.gameObject.name} has no mesh.");
            }
        }
    }

    private static void AddMeshInstance(
        Mesh mesh,
        Transform childTransform,
        Transform parentTransform,
        List<CombineInstance> combineInstances)
    {
        CombineInstance instance = new CombineInstance
        {
            mesh = mesh,
            transform = parentTransform.worldToLocalMatrix * childTransform.localToWorldMatrix
        };

        combineInstances.Add(instance);
    }

    private static Mesh SaveOrUpdateMeshAsset(Mesh newCombinedMesh, string assetPath)
    {
        Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existingMesh != null)
        {
            EditorUtility.CopySerialized(newCombinedMesh, existingMesh);
            Object.DestroyImmediate(newCombinedMesh);
            EditorUtility.SetDirty(existingMesh);
            return existingMesh;
        }

        AssetDatabase.CreateAsset(newCombinedMesh, assetPath);
        return newCombinedMesh;
    }

    private static void ApplyCombinedCollider(GameObject targetObject, Mesh combinedMesh)
    {
        MeshCollider collider = targetObject.GetComponent<MeshCollider>();
        if (collider == null)
        {
            collider = targetObject.AddComponent<MeshCollider>();
        }

        collider.sharedMesh = null;
        collider.sharedMesh = combinedMesh;

        Collider[] childColliders = targetObject.GetComponentsInChildren<Collider>(true);
        foreach (Collider childCollider in childColliders)
        {
            if (childCollider.gameObject != targetObject)
            {
                Object.DestroyImmediate(childCollider);
            }
        }
    }

    private static void EnsureFolderExists()
    {
        if (!AssetDatabase.IsValidFolder(MeshFolder))
        {
            AssetDatabase.CreateFolder("Assets", "CombinedMeshes");
        }
    }
}