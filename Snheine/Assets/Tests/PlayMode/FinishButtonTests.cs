using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class FinishButtonTests
{
    [UnityTest]
    public IEnumerator SetSelected_TogglesHighlightAndScale()
    {
        var go = new GameObject("Btn");
        var highlight = new GameObject("Highlight");
        highlight.transform.SetParent(go.transform);
        var btn = go.AddComponent<FinishButton>();
        btn.selectionHighlight = highlight;
        yield return null;

        btn.SetSelected(true);
        Assert.IsTrue(highlight.activeSelf);
        Assert.AreEqual(Vector3.one * 1.1f, go.transform.localScale);

        btn.SetSelected(false);
        Assert.IsFalse(highlight.activeSelf);
        Assert.AreEqual(Vector3.one, go.transform.localScale);

        // Исправлено: добавлено UnityEngine.
        UnityEngine.Object.DestroyImmediate(go);
    }

    [UnityTest]
    public IEnumerator Setup_AssignsIndexAndClearsPreviousListeners()
    {
        var go = new GameObject("Btn");
        var button = go.AddComponent<Button>();
        var btn = go.AddComponent<FinishButton>();
        var ui = new GameObject("UI").AddComponent<BuildingEditorUI>();

        // Ставим "мусорный" листенер, чтобы проверить, что RemoveAllListeners его уберёт
        int junkCalls = 0;
        button.onClick.AddListener(() => junkCalls++);

        btn.Setup(5, ui);
        yield return null;

        Assert.AreEqual(5, btn.materialIndex);

        // Вызов — старый листенер не должен сработать
        button.onClick.Invoke();
        Assert.AreEqual(0, junkCalls);

        // Исправлено: добавлено UnityEngine.
        UnityEngine.Object.DestroyImmediate(go);
        UnityEngine.Object.DestroyImmediate(ui.gameObject);
    }

    [UnityTest]
    public IEnumerator SetPreviewColor_AppliesColor()
    {
        var shader = Shader.Find("Standard")
                  ?? Shader.Find("Universal Render Pipeline/Lit")
                  ?? Shader.Find("Sprites/Default");
        Assume.That(shader, Is.Not.Null, "No suitable shader");

        var go = new GameObject("Btn");
        var imgGo = new GameObject("Image");
        imgGo.transform.SetParent(go.transform);

        // ИСПРАВЛЕНО: Image заменен на RawImage
        var image = imgGo.AddComponent<RawImage>();

        var btn = go.AddComponent<FinishButton>();
        btn.buttonImage = image;

        var mat = new Material(shader);
        Color red = Color.red;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", red);
        else if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", red);
        yield return null;

        btn.SetPreviewColor(mat);

        Assert.AreEqual(red, image.color);

        // Исправлено: добавлено UnityEngine.
        UnityEngine.Object.DestroyImmediate(go);
        UnityEngine.Object.DestroyImmediate(mat);
    }
}