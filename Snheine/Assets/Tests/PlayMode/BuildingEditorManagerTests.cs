using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class BuildingEditorManagerTests
{
    private GameObject _managerGo, _registryGo, _previewGo, _prefab;
    private BuildingEditorManager _manager;
    private ModelRegistry _registry;
    private int _opened, _saved, _cancelled;

    [SetUp]
    public void Setup()
    {
        _opened = _saved = _cancelled = 0;

        // --- Registry ---
        _registryGo = new GameObject("Reg");
        _registry = _registryGo.AddComponent<ModelRegistry>();
        _registry.buildingPrefabs.Clear();

        // --- Prefab (неактивный, с 2 модул€ми) ---
        _prefab = new GameObject("TestBuildingPrefab");
        _prefab.SetActive(false);
        var mod1 = new GameObject("Mod1"); mod1.transform.SetParent(_prefab.transform);
        var mod2 = new GameObject("Mod2"); mod2.transform.SetParent(_prefab.transform);
        var prefabCfg = _prefab.AddComponent<ModularBuildingConfig>();
        ReflectionHelper.SetPrivate(prefabCfg, "floorModules", new[] { mod1, mod2 });

        _registry.buildingPrefabs.Add(_prefab);

        // --- PreviewPoint ---
        _previewGo = new GameObject("Preview");
        _previewGo.transform.position = new Vector3(1, 2, 3);

        // --- Manager ---
        _managerGo = new GameObject("Mgr");
        _manager = _managerGo.AddComponent<BuildingEditorManager>();
        _manager.registry = _registry;
        _manager.previewPoint = _previewGo.transform;

        _manager.onEditOpened.AddListener(() => _opened++);
        _manager.onEditSaved.AddListener(() => _saved++);
        _manager.onEditCancelled.AddListener(() => _cancelled++);
    }

    [TearDown]
    public void Teardown()
    {
        if (_manager != null) _manager.CancelEdit();

        var tpl = GameObject.Find("_BuildingTemplates");
        if (tpl != null) Object.DestroyImmediate(tpl);

        foreach (var go in Object.FindObjectsOfType<GameObject>())
            if (go != null && go.name.EndsWith("_Draft"))
                Object.DestroyImmediate(go);

        if (_managerGo) Object.DestroyImmediate(_managerGo);
        if (_registryGo) Object.DestroyImmediate(_registryGo);
        if (_previewGo) Object.DestroyImmediate(_previewGo);
        if (_prefab) Object.DestroyImmediate(_prefab);
    }

    // ---- BeginEdit ----

    [UnityTest]
    public IEnumerator BeginEdit_NoRegistry_ReturnsFalse()
    {
        _manager.registry = null;
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));

        bool ok = _manager.BeginEdit(0);
        yield return null;

        Assert.IsFalse(ok);
        Assert.IsFalse(_manager.IsSessionActive);
        Assert.AreEqual(0, _opened);
    }

    [UnityTest]
    public IEnumerator BeginEdit_InvalidIndex_ReturnsFalse()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        bool ok = _manager.BeginEdit(99);
        yield return null;

        Assert.IsFalse(ok);
        Assert.IsFalse(_manager.IsSessionActive);
    }

    [UnityTest]
    public IEnumerator BeginEdit_ValidIndex_StartsSessionAndFiresEvent()
    {
        bool ok = _manager.BeginEdit(0);
        yield return null;

        Assert.IsTrue(ok);
        Assert.IsTrue(_manager.IsSessionActive);
        Assert.IsNotNull(_manager.CurrentConfig);
        Assert.AreEqual(1, _opened);
        Assert.AreEqual(1, _manager.CurrentConfig.CurrentFloorCount);
        Assert.AreEqual(3, _manager.CurrentConfig.MaxFloorCount);
    }

    [UnityTest]
    public IEnumerator BeginEdit_WhileActive_CancelsPreviousFirst()
    {
        _manager.BeginEdit(0);
        yield return null;
        Assert.AreEqual(1, _opened);
        Assert.AreEqual(0, _cancelled);

        _manager.BeginEdit(0);
        yield return null;

        Assert.AreEqual(2, _opened);
        Assert.AreEqual(1, _cancelled);
    }

    // ---- CancelEdit ----

    [UnityTest]
    public IEnumerator CancelEdit_WithoutSession_NoEvent()
    {
        _manager.CancelEdit();
        yield return null;
        Assert.AreEqual(0, _cancelled);
        Assert.IsFalse(_manager.IsSessionActive);
    }

    [UnityTest]
    public IEnumerator CancelEdit_WithSession_ClearsAndFires()
    {
        _manager.BeginEdit(0);
        yield return null;

        _manager.CancelEdit();
        yield return null;

        Assert.IsFalse(_manager.IsSessionActive);
        Assert.IsNull(_manager.CurrentConfig);
        Assert.AreEqual(1, _cancelled);
    }

    // ---- SaveEdit ----

    [UnityTest]
    public IEnumerator SaveEdit_WithoutSession_NoEvent()
    {
        _manager.SaveEdit();
        yield return null;

        Assert.AreEqual(-1, _manager.LastSavedIndex);
        Assert.AreEqual(0, _saved);
    }

    [UnityTest]
    public IEnumerator SaveEdit_WithSession_WritesTemplateToRegistry()
    {
        _manager.BeginEdit(0);
        yield return null;

        _manager.SaveEdit();
        yield return null;

        Assert.IsFalse(_manager.IsSessionActive);
        Assert.IsNull(_manager.CurrentConfig);
        Assert.AreEqual(0, _manager.LastSavedIndex);
        Assert.AreEqual(1, _saved);

        var template = _registry.buildingPrefabs[0];
        Assert.IsNotNull(template);
        Assert.IsTrue(template.name.EndsWith("_Template"));
        Assert.IsFalse(template.activeSelf);
        Assert.AreEqual("_BuildingTemplates", template.transform.parent.name);
    }

    // ---- ƒелегирование ----

    [UnityTest]
    public IEnumerator IncrementFloors_Delegates_WhenActive()
    {
        _manager.BeginEdit(0);
        yield return null;
        int before = _manager.CurrentConfig.CurrentFloorCount;

        _manager.IncrementFloors();
        yield return null;

        Assert.AreEqual(before + 1, _manager.CurrentConfig.CurrentFloorCount);
    }

    [UnityTest]
    public IEnumerator IncrementFloors_Noop_WhenNotActive()
    {
        // нет сессии Ч не должно падать
        Assert.DoesNotThrow(() => _manager.IncrementFloors());
        yield return null;
    }

    [UnityTest]
    public IEnumerator NextFinish_Noop_WhenNotActive()
    {
        Assert.DoesNotThrow(() => _manager.NextFinish());
        Assert.DoesNotThrow(() => _manager.PrevFinish());
        Assert.DoesNotThrow(() => _manager.DecrementFloors());
        yield return null;
    }
}