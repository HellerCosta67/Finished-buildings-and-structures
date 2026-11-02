using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class SyncButtonNamesTests
{
    [UnityTest]
    public IEnumerator Start_AssignsNamesToButtons()
    {
        var registryGo = new GameObject("Reg");
        var registry = registryGo.AddComponent<ModelRegistry>();
        var prefab = new GameObject("PrefabName");
        registry.buildingPrefabs.Add(prefab);
        registry.buildingNames.Add("Beautiful");

        var buttonGo = new GameObject("Btn");
        var textGo = new GameObject("Text");
        textGo.transform.SetParent(buttonGo.transform);
        var text = textGo.AddComponent<Text>();

        var syncGo = new GameObject("Sync");
        var sync = syncGo.AddComponent<SyncButtonNames>();
        sync.registry = registry;
        sync.buttons.Add(buttonGo);

        yield return null; // Start

        Assert.AreEqual("Beautiful", text.text);

        Object.DestroyImmediate(prefab);
        Object.DestroyImmediate(registryGo);
        Object.DestroyImmediate(buttonGo);
        Object.DestroyImmediate(syncGo);
    }

    [UnityTest]
    public IEnumerator Start_MissingPrefab_LogsWarningAndSkips()
    {
        var registryGo = new GameObject("Reg");
        var registry = registryGo.AddComponent<ModelRegistry>();
        // нет префабов, но есть кнопка

        var buttonGo = new GameObject("Btn");
        var textGo = new GameObject("Text");
        textGo.transform.SetParent(buttonGo.transform);
        var text = textGo.AddComponent<Text>();

        var syncGo = new GameObject("Sync");
        var sync = syncGo.AddComponent<SyncButtonNames>();
        sync.registry = registry;
        sync.buttons.Add(buttonGo);

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));
        yield return null;

        Assert.AreNotEqual("Beautiful", text.text); // текст остался прежним

        Object.DestroyImmediate(registryGo);
        Object.DestroyImmediate(buttonGo);
        Object.DestroyImmediate(syncGo);
    }
}