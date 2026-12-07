using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class TutorialManagerTests
{
    private GameObject hostGo;
    private TutorialManager manager;

    [SetUp]
    public void SetUp()
    {
        hostGo = new GameObject("TutorialHost");
        manager = hostGo.AddComponent<TutorialManager>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(hostGo);
    }

    [UnityTest]
    public IEnumerator StartTutorial_ActivatesTutorial()
    {
        manager.StartTutorial();
        yield return null;
        Assert.IsTrue(manager.IsTutorialActive);
    }

    [UnityTest]
    public IEnumerator StartTutorial_Twice_DoesNothingSecondTime()
    {
        manager.StartTutorial();
        manager.StartTutorial();
        yield return null;
        Assert.IsTrue(manager.IsTutorialActive);
    }

    [UnityTest]
    public IEnumerator SkipTutorial_DisablesTutorial()
    {
        manager.StartTutorial();
        manager.SkipTutorial();
        yield return null;
        Assert.IsFalse(manager.IsTutorialActive);
    }
}