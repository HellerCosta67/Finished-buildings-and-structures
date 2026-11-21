using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class FoundationGeneratorTests
{
    [UnityTest]
    public IEnumerator GenerateFoundation_WithoutRenderers_LogsError()
    {
        var go = new GameObject("NoRenderers");
        var gen = go.AddComponent<FoundationGenerator>();

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        gen.GenerateFoundation(go);
        yield return null;

        Object.DestroyImmediate(go);
    }

    [UnityTest]
    public IEnumerator GenerateFoundation_WithCube_CreatesFoundationChild()
    {
        var root = new GameObject("Building");

        // Куб как "здание" (у него есть MeshRenderer и BoxCollider)
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.transform.SetParent(root.transform);
        cube.transform.localPosition = Vector3.zero;

        var gen = root.AddComponent<FoundationGenerator>();
        gen.useTerrainIfAvailable = false;
        gen.groundLayer = 0; // ничего не найдёт → bottomY = topY (clamped)

        yield return null;

        gen.GenerateFoundation(root);
        yield return null;

        // Ожидаем дочерний объект "..._Foundation" с MeshFilter+MeshRenderer
        var foundation = root.transform.Find(root.name + "_Foundation");
        Assert.IsNotNull(foundation);
        Assert.IsNotNull(foundation.GetComponent<MeshFilter>());
        Assert.IsNotNull(foundation.GetComponent<MeshRenderer>());
        Assert.IsNotNull(foundation.GetComponent<MeshFilter>().sharedMesh);
        Assert.Greater(foundation.GetComponent<MeshFilter>().sharedMesh.vertexCount, 0);

        Object.DestroyImmediate(root);
    }
}