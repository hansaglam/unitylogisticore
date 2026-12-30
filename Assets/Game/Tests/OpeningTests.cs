using LogistiCore.Backend;
using LogistiCore.Map;
using LogistiCore.Opening;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>The opening film: its times and shapes, when it lets the game through, and its scene.</summary>
    public class OpeningTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2868f, 1320f), new Vector2(1024f, 768f), new Vector2(2400f, 1080f)
        };

        // ---- letting the game through

        [TestCase(ClientBackendPhase.Idle, CompanySetupStep.Idle, false, false, false, ExpectedResult = false, TestName = "Before the connection is tried it waits")]
        [TestCase(ClientBackendPhase.Starting, CompanySetupStep.Idle, false, false, false, ExpectedResult = false, TestName = "While connecting it waits")]
        [TestCase(ClientBackendPhase.Ready, CompanySetupStep.ReadCompany, false, false, false, ExpectedResult = false, TestName = "While the company is read it waits")]
        [TestCase(ClientBackendPhase.Ready, CompanySetupStep.Done, false, false, false, ExpectedResult = true, TestName = "With the company read it opens")]
        [TestCase(ClientBackendPhase.Ready, CompanySetupStep.NeedName, true, false, false, ExpectedResult = true, TestName = "It opens for the company name")]
        [TestCase(ClientBackendPhase.Ready, CompanySetupStep.Idle, false, false, false, ExpectedResult = true, TestName = "It opens for the welcome")]
        [TestCase(ClientBackendPhase.Ready, CompanySetupStep.ReadCompany, false, true, false, ExpectedResult = true, TestName = "It opens when the server is out of reach")]
        [TestCase(ClientBackendPhase.Starting, CompanySetupStep.Idle, false, false, true, ExpectedResult = true, TestName = "It never covers a first run screen")]
        [TestCase(ClientBackendPhase.Offline, CompanySetupStep.Idle, false, false, false, ExpectedResult = true, TestName = "It opens without a backend")]
        [TestCase(ClientBackendPhase.Failed, CompanySetupStep.Idle, false, false, false, ExpectedResult = true, TestName = "It opens when the connection failed")]
        public bool Gate(ClientBackendPhase phase, CompanySetupStep step, bool needsPlayer, bool outOfReach, bool card)
        {
            return OpeningGate.Open(phase, step, needsPlayer, outOfReach, card);
        }

        // ---- the film

        [Test]
        public void Film_StandsStillBeforeTheMapTakesTheMainThread()
        {
            Assert.Greater(OpeningMotion.Calm, OpeningMotion.Burst + 0.7f, "the name has landed");
            Assert.Less(OpeningMotion.Calm, OpeningMotion.End);
            Assert.LessOrEqual(OpeningMotion.End, 5.5f, "the owner asked for a short film");
        }

        [Test]
        public void Plane_NeverJumpsBetweenTwoFrames()
        {
            foreach (var screen in Screens)
            {
                var unit = OpeningMotion.Unit(screen.x, screen.y);
                var last = OpeningMotion.Flight(OpeningMotion.Turning, screen.x, screen.y);
                const float step = 1f / 240f;
                for (var t = OpeningMotion.Turning + step; t < OpeningMotion.Leaving + 0.4f; t += step)
                {
                    var now = OpeningMotion.Flight(t, screen.x, screen.y);
                    Assert.Less((now.Point - last.Point).magnitude, 14f * unit, "at " + t + " on " + screen);
                    Assert.Less(Vector3.Angle(now.Nose, last.Nose), 6f, "nose at " + t + " on " + screen);
                    Assert.Less(Vector3.Angle(now.Roof, last.Roof), 6f, "roof at " + t + " on " + screen);
                    last = now;
                }
            }
        }

        [Test]
        public void Name_FitsBetweenTheNotches()
        {
            const float spacing = 0.004f;
            Assert.AreEqual(11, OpeningLetters.Name.Length);
            Assert.AreEqual("BUILD YOUR ROUTE".Length, OpeningLetters.Line.Length);
            var wide = OpeningLetters.Width(OpeningLetters.Name, spacing);
            foreach (var screen in Screens)
            {
                var unit = OpeningMotion.Unit(screen.x, screen.y);
                var width = 500f * unit / (wide + spacing) * wide;
                // A notch takes about 59 of 844 points on each side.
                Assert.LessOrEqual(width, screen.x * (1f - 2f * 59f / 844f), "on " + screen);
            }
        }

        [Test]
        public void Picture_KeepsTheScreensShapeAndIsNeverHuge()
        {
            Assert.AreEqual(new Vector2Int(2347, 1080), OpeningView.PictureSize(2868, 1320, 8000));
            Assert.AreEqual(new Vector2Int(1760, 810), OpeningView.PictureSize(2868, 1320, 3000));
            Assert.AreEqual(new Vector2Int(844, 390), OpeningView.PictureSize(844, 390, 8000));
        }

        [Test]
        public void EveryMoment_IsPaintedWithoutRunningOutOfRoom()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("No graphics device.");
            var view = OpenView(out var scene);
            try
            {
                using (var picture = new OpeningPicture(view.Art, 422, 195))
                {
                    for (var t = 0f; t <= OpeningMotion.End + 2f; t += 0.05f)
                    {
                        picture.Render(t, t > OpeningMotion.End ? 1f : 0f, 40f);
                        Assert.IsFalse(picture.RanOut, "at " + t);
                    }
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void Painting_AllocatesNothingPerFrame()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("No graphics device.");
            var view = OpenView(out var scene);
            try
            {
                using (var picture = new OpeningPicture(view.Art, 422, 195))
                {
                    picture.Render(1.2f);
                    Assert.That(() =>
                    {
                        picture.Render(1.2f);
                        picture.Render(2.4f);
                        picture.Render(3.8f);
                        picture.Render(4.2f);
                        picture.Render(6f, 1f, 40f);
                    }, Is.Not.AllocatingGCMemory());
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        // ---- the scene

        [Test]
        public void Scene_IsTheFirstInTheBuildAndHasEverything()
        {
            Assert.AreEqual(OpeningView.ScenePath, EditorBuildSettings.scenes[0].path);
            Assert.IsTrue(EditorBuildSettings.scenes[0].enabled);
            var view = OpenView(out var scene);
            try
            {
                Assert.IsTrue(view.Ready, "pictures and shaders");
                var camera = scene.GetRootGameObjects()[0].GetComponent<Camera>();
                Assert.IsNotNull(camera);
                Assert.AreEqual(0, camera.cullingMask, "the film is painted by its own canvas");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static OpeningView OpenView(out Scene scene)
        {
            scene = EditorSceneManager.OpenScene(OpeningView.ScenePath, OpenSceneMode.Additive);
            foreach (var root in scene.GetRootGameObjects())
            {
                var view = root.GetComponent<OpeningView>();
                if (view != null)
                    return view;
            }

            Assert.Fail("The scene has no OpeningView.");
            return null;
        }
    }
}
