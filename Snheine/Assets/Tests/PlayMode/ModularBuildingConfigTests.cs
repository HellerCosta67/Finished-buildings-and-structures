using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class ModularBuildingConfigTests
{
    private struct Setup
    {
        public GameObject root;
        public ModularBuildingConfig config;
        public GameObject[] modules;
        public Material[] finishes;
        public MeshRenderer renderer;
    }

    private Setup CreateConfig(int moduleCount, int finishCount = 0, int initialFloors = 1)
    {
        var root = new GameObject("TestBuilding");
        root.SetActive(false); // Awake отложен

        var modules = new GameObject[moduleCount];
        for (int i = 0; i < moduleCount; i++)
        {
            modules[i] = new GameObject($"Module{i}");
            modules[i].transform.SetParent(root.transform);
        }

        var cfg = root.AddComponent<ModularBuildingConfig>();
        ReflectionHelper.SetPrivate(cfg, "floorModules", modules);
        ReflectionHelper.SetPrivate(cfg, "initialFloorCount", initialFloors);

        Material[] finishes = null;
        MeshRenderer mr = null;

        if (finishCount > 0)
        {
            var shader = Shader.Find("Standard")
                      ?? Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Sprites/Default");
            Assume.That(shader, Is.Not.Null, "No suitable shader for test materials");

            finishes = new Material[finishCount];
            for (int i = 0; i < finishCount; i++)
                finishes[i] = new Material(shader) { name = $"Mat{i}" };
            ReflectionHelper.SetPrivate(cfg, "availableFinishes", finishes);

            var rendererGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rendererGo.transform.SetParent(root.transform);
            mr = rendererGo.GetComponent<MeshRenderer>();
            ReflectionHelper.SetPrivate(cfg, "finishRenderers", new[] { mr });
        }

        root.SetActive(true); // Awake + Initialize

        return new Setup
        {
            root = root,
            config = cfg,
            modules = modules,
            finishes = finishes,
            renderer = mr
        };
    }

    private static void Cleanup(Setup s)
    {
        if (s.root != null) Object.DestroyImmediate(s.root);
        if (s.finishes != null)
            foreach (var m in s.finishes) if (m != null) Object.DestroyImmediate(m);
    }

    // ---------- Этажи ----------

    [UnityTest]
    public IEnumerator MaxFloorCount_DerivedFromModules()
    {
        var s = CreateConfig(moduleCount: 3);
        yield return null;

        Assert.AreEqual(1, s.config.MinFloorCount);
        Assert.AreEqual(4, s.config.MaxFloorCount); // 1 + 3
        Assert.AreEqual(1, s.config.CurrentFloorCount);

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator ApplyFloorCount_ClampsToRange()
    {
        var s = CreateConfig(moduleCount: 3);
        yield return null;

        s.config.ApplyFloorCount(0);
        Assert.AreEqual(1, s.config.CurrentFloorCount);

        s.config.ApplyFloorCount(999);
        Assert.AreEqual(4, s.config.CurrentFloorCount);

        s.config.ApplyFloorCount(2);
        Assert.AreEqual(2, s.config.CurrentFloorCount);

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator IncrementFloors_StopsAtMax()
    {
        var s = CreateConfig(moduleCount: 2); // Max = 3
        yield return null;

        s.config.IncrementFloors();
        s.config.IncrementFloors();
        s.config.IncrementFloors(); // уже на максимуме

        Assert.AreEqual(3, s.config.CurrentFloorCount);
        Assert.IsFalse(s.config.CanIncreaseFloors);

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator DecrementFloors_StopsAtMin()
    {
        var s = CreateConfig(moduleCount: 2, initialFloors: 3);
        yield return null;

        s.config.DecrementFloors();
        s.config.DecrementFloors();
        s.config.DecrementFloors();

        Assert.AreEqual(1, s.config.CurrentFloorCount);
        Assert.IsFalse(s.config.CanDecreaseFloors);

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator Modules_ActiveStateFollowsFloorCount()
    {
        var s = CreateConfig(moduleCount: 3);
        yield return null;

        s.config.ApplyFloorCount(1);
        Assert.IsFalse(s.modules[0].activeSelf);
        Assert.IsFalse(s.modules[1].activeSelf);
        Assert.IsFalse(s.modules[2].activeSelf);

        s.config.ApplyFloorCount(3);
        Assert.IsTrue(s.modules[0].activeSelf);
        Assert.IsTrue(s.modules[1].activeSelf);
        Assert.IsFalse(s.modules[2].activeSelf);

        s.config.ApplyFloorCount(4);
        Assert.IsTrue(s.modules[2].activeSelf);

        Cleanup(s);
    }

    // ---------- Отделка ----------

    [UnityTest]
    public IEnumerator NextFinish_CyclesAndWraps()
    {
        var s = CreateConfig(moduleCount: 0, finishCount: 3);
        yield return null;

        Assert.AreEqual(0, s.config.CurrentFinishIndex);
        s.config.NextFinish(); Assert.AreEqual(1, s.config.CurrentFinishIndex);
        s.config.NextFinish(); Assert.AreEqual(2, s.config.CurrentFinishIndex);
        s.config.NextFinish(); Assert.AreEqual(0, s.config.CurrentFinishIndex); // wrap

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator PrevFinish_WrapsBackwards()
    {
        var s = CreateConfig(moduleCount: 0, finishCount: 3);
        yield return null;

        Assert.AreEqual(0, s.config.CurrentFinishIndex);
        s.config.PrevFinish(); Assert.AreEqual(2, s.config.CurrentFinishIndex);
        s.config.PrevFinish(); Assert.AreEqual(1, s.config.CurrentFinishIndex);

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator ApplyFinish_ReplacesMaterialSlots()
    {
        var s = CreateConfig(moduleCount: 0, finishCount: 2);
        yield return null;

        s.config.ApplyFinish(1);
        Assert.AreEqual(1, s.config.CurrentFinishIndex);
        Assert.AreSame(s.finishes[1], s.renderer.sharedMaterial);

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator ApplyFinish_InvalidIndex_KeepsState()
    {
        var s = CreateConfig(moduleCount: 0, finishCount: 2);
        yield return null;
        int before = s.config.CurrentFinishIndex;

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(".*"));
        s.config.ApplyFinish(99);

        Assert.AreEqual(before, s.config.CurrentFinishIndex);

        Cleanup(s);
    }

    [UnityTest]
    public IEnumerator NextFinish_WhenNoFinishes_DoesNothing()
    {
        var s = CreateConfig(moduleCount: 0, finishCount: 0);
        yield return null;

        Assert.AreEqual(0, s.config.FinishCount);
        int before = s.config.CurrentFinishIndex;
        s.config.NextFinish();
        Assert.AreEqual(before, s.config.CurrentFinishIndex);

        Cleanup(s);
    }

    // ---------- Сохранение как шаблон ----------

    [UnityTest]
    public IEnumerator PrepareAsCatalogTemplate_FreezesCurrentState()
    {
        var s = CreateConfig(moduleCount: 3, finishCount: 2);
        yield return null;

        s.config.ApplyFloorCount(3);
        s.config.ApplyFinish(1);
        s.config.PrepareAsCatalogTemplate();

        int initialFloors = ReflectionHelper.GetPrivate<int>(s.config, "initialFloorCount");
        int initialFinish = ReflectionHelper.GetPrivate<int>(s.config, "initialFinishIndex");

        Assert.AreEqual(3, initialFloors);
        Assert.AreEqual(1, initialFinish);

        Cleanup(s);
    }
}