using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ModelRegistryTests
{
    private GameObject _go;
    private ModelRegistry _registry;
    private readonly List<GameObject> _toDestroy = new();

    [SetUp]
    public void Setup()
    {
        _go = new GameObject("TestRegistry");
        _registry = _go.AddComponent<ModelRegistry>();
    }

    [TearDown]
    public void Teardown()
    {
        Object.DestroyImmediate(_go);
        foreach (var g in _toDestroy) if (g != null) Object.DestroyImmediate(g);
        _toDestroy.Clear();
    }

    private GameObject NewPrefab(string name)
    {
        var g = new GameObject(name);
        _toDestroy.Add(g);
        return g;
    }

    [Test]
    public void GetPrefab_ValidIndex_ReturnsItem()
    {
        var p1 = NewPrefab("P1");
        var p2 = NewPrefab("P2");
        _registry.buildingPrefabs.Add(p1);
        _registry.buildingPrefabs.Add(p2);

        Assert.AreSame(p1, _registry.GetPrefab(0));
        Assert.AreSame(p2, _registry.GetPrefab(1));
    }

    [Test]
    public void GetPrefab_InvalidIndex_ReturnsNull()
    {
        _registry.buildingPrefabs.Add(NewPrefab("P1"));
        Assert.IsNull(_registry.GetPrefab(-1));
        Assert.IsNull(_registry.GetPrefab(99));
    }

    [Test]
    public void GetPrefab_NullEntry_ReturnsNull()
    {
        _registry.buildingPrefabs.Add(null);
        Assert.IsNull(_registry.GetPrefab(0));
    }

    [Test]
    public void GetName_PrefersBuildingNames()
    {
        _registry.buildingPrefabs.Add(NewPrefab("PrefabName"));
        _registry.buildingNames.Add("Beautiful");

        Assert.AreEqual("Beautiful", _registry.GetName(0));
    }

    [Test]
    public void GetName_FallsBackToPrefabName()
    {
        _registry.buildingPrefabs.Add(NewPrefab("PrefabName"));
        // buildingNames пуст

        Assert.AreEqual("PrefabName", _registry.GetName(0));
    }

    [Test]
    public void GetName_BothOutOfRange_ReturnsUnknown()
    {
        Assert.AreEqual("Unknown", _registry.GetName(-1));
        Assert.AreEqual("Unknown", _registry.GetName(42));
    }

    [Test]
    public void GetName_PrefabNull_FallsBackToUnknown()
    {
        _registry.buildingPrefabs.Add(null);
        Assert.AreEqual("Unknown", _registry.GetName(0));
    }
}