using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class VRCanvasManagerTests
{
    private GameObject camGo;
    private GameObject canvasGo;
    private VRCanvasManager manager;

    [SetUp]
    public void SetUp()
    {
        camGo = new GameObject("Cam");
        camGo.AddComponent<Camera>();
        camGo.tag = "MainCamera";
        camGo.transform.position = Vector3.zero;
        camGo.transform.rotation = Quaternion.identity;

        canvasGo = new GameObject("Canvas");
        canvasGo.AddComponent<Canvas>();

        var host = new GameObject("Host");
        manager = host.AddComponent<VRCanvasManager>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(canvasGo);
        Object.DestroyImmediate(manager.gameObject);
    }

    [UnityTest]
    public IEnumerator Canvas_IsPlacedInFrontOfCamera()
    {
        // подготовить entry через рефлексию или добавить public setter
        var entry = new VRCanvasManager.CanvasEntry
        {
            canvas = canvasGo,
            distance = 2f,
            offset = Vector3.zero
        };

        // ВАЖНО: нужно добавить в VRCanvasManager метод SetCanvasesForTest(CanvasEntry[])
        // или сделать поле internal + InternalsVisibleTo
        manager.SetCanvasesForTest(new[] { entry });

        yield return null; // Awake + LateUpdate

        Assert.That(canvasGo.transform.position.z, Is.EqualTo(2f).Within(0.01f),
            "Canvas должен быть перед камерой на расстоянии 2м");
    }

    [Test]
    public void ComputeTargetPosition_KeepUpright_IgnoresCameraPitch()
    {
        var entry = new VRCanvasManager.CanvasEntry { distance = 3f, offset = Vector3.zero };
        var pos = VRCanvasManager.ComputeTargetPosition (
            Vector3.zero,
            new Vector3(0, 0, 1),   // forward
            new Vector3(1, 0, 0),   // right
            new Vector3(0, 1, 0),   // up
            entry,
            keepUpright: true);

        Assert.That(pos.z, Is.EqualTo(3f).Within(0.01f));
        Assert.That(pos.y, Is.EqualTo(0f).Within(0.01f));
    }
}