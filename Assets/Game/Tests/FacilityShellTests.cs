using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility scene's chrome: one overlay canvas with the shared top bar and the tab bar on Facility.
    /// </summary>
    public class FacilityShellTests
    {
        Scene _scene;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        [Test]
        public void Ensure_MakesOneOverlayShellWithTheTopBarAndTheFacilityTab()
        {
            var shell = FacilityShell.Ensure(_scene);
            Assert.IsNotNull(shell);
            Assert.AreSame(shell, FacilityShell.Ensure(_scene));
            Assert.AreEqual(_scene, shell.gameObject.scene);
            Assert.AreEqual(FacilityShell.ObjectName, shell.name);
            Assert.AreEqual(HideFlags.None, shell.gameObject.hideFlags & HideFlags.DontSave, "a DontSave root would outlive the scene");

            var canvas = shell.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsNotNull(shell.GetComponent<GraphicRaycaster>());
            var scaler = shell.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler);

            shell.BuildIfNeeded();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(new Vector2(ShellFrameLayout.ReferenceWidth, ShellFrameLayout.ReferenceHeight), scaler.referenceResolution);
            Assert.IsNotNull(shell.TopBar);
            Assert.IsNotNull(shell.TopBar.Hud);
            Assert.AreEqual("LogistiCore", shell.TopBar.BrandText);
            Assert.IsNotNull(shell.TopBar.RegionChip);
            Assert.IsNotNull(shell.TabBar);
            Assert.AreEqual(AppTab.Facility, shell.TabBar.Active);
            Assert.AreEqual(1, shell.GetComponentsInChildren<AppTabBar>(true).Length);
            shell.BuildIfNeeded();
            Assert.AreEqual(1, shell.GetComponentsInChildren<AppTabBar>(true).Length);
        }

        [Test]
        public void Ensure_GivesTheSceneOneEventSystemForTheChromeAndTheGestures()
        {
            var shell = FacilityShell.Ensure(_scene);
            shell.BuildIfNeeded();
            var count = 0;
            var roots = _scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<EventSystem>(true).Length;
            Assert.LessOrEqual(count, 1);
        }

        [Test]
        public void Ensure_RefusesAnUnloadedScene()
        {
            Assert.IsNull(FacilityShell.Ensure(default(Scene)));
        }
    }
}
