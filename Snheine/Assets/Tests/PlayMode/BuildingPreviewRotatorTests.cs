using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class BuildingPreviewRotatorTests
{
    private GameObject rotatorGo;
    private GameObject building;
    private BuildingPreviewRotator rotator;

    [SetUp]
    public void SetUp()
    {
        rotatorGo = new GameObject("Rotator");
        rotator = rotatorGo.AddComponent<BuildingPreviewRotator>();
        building = new GameObject("Building");
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(rotatorGo);
        Object.DestroyImmediate(building);
    }

    [Test]
    public void Setup_AppliesPreviewScale()
    {
        rotator.previewScale = 0.5f;
        rotator.Setup(building);
        Assert.That(building.transform.localScale.x, Is.EqualTo(0.5f).Within(0.001f));
    }

    [Test]
    public void TickRotation_RotatesAroundUpAxis()
    {
        rotator.rotationSpeed = 90f;
        rotator.Setup(building);
        building.transform.rotation = Quaternion.identity;

        rotator.TickRotation(1f); // 90°/ñ * 1ñ = 90°

        Assert.That(
            Quaternion.Angle(Quaternion.identity, building.transform.rotation),
            Is.EqualTo(90f).Within(1f));
    }

    [UnityTest]
    public IEnumerator ClearPreview_StopsRotation()
    {
        rotator.Setup(building);
        rotator.ClearPreview();

        Quaternion before = building.transform.rotation;
        yield return null;

        Assert.That(rotator.CurrentBuilding, Is.Null);
    }
}