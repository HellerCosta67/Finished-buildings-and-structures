using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class BuildingSelectionUITests
{
    [UnityTest]
    public IEnumerator SelectBuilding_PassesNameAndActivatesCanvas()
    {
        var canvas = new GameObject("ActionCanvas");
        canvas.SetActive(false);

        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<BuildingSelectionUI>();
        ui.actionCanvas = canvas;

        var nameGo = new GameObject("Name");
        var nameTmp = nameGo.AddComponent<TextMeshProUGUI>();
        ui.selectedBuildingName = nameTmp;

        var targetImgGo = new GameObject("Target");
        var targetImg = targetImgGo.AddComponent<Image>();
        ui.selectedBuildingImage = targetImg;

        var buttonGo = new GameObject("Btn");
        var textGo = new GameObject("Text");
        textGo.transform.SetParent(buttonGo.transform);
        var btnTmp = textGo.AddComponent<TextMeshProUGUI>();
        btnTmp.text = "My Building";

        yield return null;

        ui.SelectBuilding(buttonGo);

        Assert.AreEqual("My Building", nameTmp.text);
        Assert.IsTrue(canvas.activeSelf);

        Object.DestroyImmediate(canvas);
        Object.DestroyImmediate(uiGo);
        Object.DestroyImmediate(nameGo);
        Object.DestroyImmediate(targetImgGo);
        Object.DestroyImmediate(buttonGo);
    }

    [UnityTest]
    public IEnumerator SelectBuilding_NullButton_LogsWarningAndReturns()
    {
        var ui = new GameObject("UI").AddComponent<BuildingSelectionUI>();
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));

        ui.SelectBuilding(null);
        yield return null;

        Object.DestroyImmediate(ui.gameObject);
    }

    [UnityTest]
    public IEnumerator SelectBuilding_NoSprite_DisablesImage()
    {
        var canvas = new GameObject("Canvas");
        canvas.SetActive(false);

        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<BuildingSelectionUI>();
        ui.actionCanvas = canvas;

        var nameGo = new GameObject("Name");
        ui.selectedBuildingName = nameGo.AddComponent<TextMeshProUGUI>();

        var imgGo = new GameObject("Target");
        var img = imgGo.AddComponent<Image>();
        ui.selectedBuildingImage = img;

        var buttonGo = new GameObject("Btn");
        var childImgGo = new GameObject("ChildImg"); // Image без спрайта
        childImgGo.transform.SetParent(buttonGo.transform);
        childImgGo.AddComponent<Image>();

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));
        yield return null;

        ui.SelectBuilding(buttonGo);

        Assert.IsFalse(img.enabled);

        Object.DestroyImmediate(canvas);
        Object.DestroyImmediate(uiGo);
        Object.DestroyImmediate(nameGo);
        Object.DestroyImmediate(imgGo);
        Object.DestroyImmediate(buttonGo);
    }
}