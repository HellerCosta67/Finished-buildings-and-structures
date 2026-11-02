using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class FixedPlacementControllerTests
{
    private GameObject _go;
    private FixedPlacementController _ctrl;

    [SetUp]
    public void Setup()
    {
        _go = new GameObject("Ctrl");
        _ctrl = _go.AddComponent<FixedPlacementController>();
    }

    [TearDown]
    public void Teardown()
    {
        if (_go) Object.DestroyImmediate(_go);
    }

    [UnityTest]
    public IEnumerator SelectModelForPlacement_NoRegistry_LogsError()
    {
        _ctrl.registry = null;
        _ctrl.spawnPoint = _go.transform;

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        _ctrl.SelectModelForPlacement(0);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SelectModelForPlacement_NoSpawnPoint_LogsError()
    {
        var regGo = new GameObject("Reg");
        var registry = regGo.AddComponent<ModelRegistry>();
        _ctrl.registry = registry;
        _ctrl.spawnPoint = null;

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        _ctrl.SelectModelForPlacement(0);
        yield return null;

        Object.DestroyImmediate(regGo);
    }

    [UnityTest]
    public IEnumerator PlaceSelectedModel_NoSelection_WarnsAndDoesNothing()
    {
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));
        _ctrl.PlaceSelectedModel();
        yield return null;
    }

    [UnityTest]
    public IEnumerator EditSelectedModel_NoSelection_Warns()
    {
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));
        _ctrl.EditSelectedModel();
        yield return null;
    }

    [UnityTest]
    public IEnumerator PlaceLastSavedModel_NoEditor_Warns()
    {
        _ctrl.buildingEditor = null;
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));
        _ctrl.PlaceLastSavedModel();
        yield return null;
    }

    [UnityTest]
    public IEnumerator PlaceLastSavedModel_EditorWithoutSaved_Warns()
    {
        var editorGo = new GameObject("Editor");
        var editor = editorGo.AddComponent<BuildingEditorManager>();
        _ctrl.buildingEditor = editor; // LastSavedIndex = -1

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));
        _ctrl.PlaceLastSavedModel();
        yield return null;

        Object.DestroyImmediate(editorGo);
    }

    [UnityTest]
    public IEnumerator ClearAllModels_EmptyList_NoThrow()
    {
        Assert.DoesNotThrow(() => _ctrl.ClearAllModels());
        yield return null;
    }
}