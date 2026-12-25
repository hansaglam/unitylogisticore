using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Fleet screen's pictures (25 Dec, night): every state of a truck, driver and trailer has its own; in the detail
    /// the words keep clear of the button and of one another in the three languages at the panel sizes phones give.
    /// </summary>
    public sealed class FleetPictureTests
    {
        /// <summary>Panel sizes in points: 16:9, a 19.5:9 phone, the same with a notch, a small phone.</summary>
        static readonly Vector2[] Panels = { new Vector2(673f, 272f), new Vector2(824f, 272f), new Vector2(730f, 259f), new Vector2(717f, 245f), new Vector2(674f, 240f) };

        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapFleetStore.ClearOverride();
            LocaleService.TrySelect("en");
        }

        [Test]
        public void EveryPicture_IsThere_AndEveryStateHasItsOwn()
        {
            foreach (var name in FleetPictures.All)
            {
                var texture = FleetPictures.Get(name);
                Assert.IsNotNull(texture, name);
                Assert.AreEqual(2f, (float)texture.width / texture.height, 0.01f, name);
                Assert.Greater(texture.mipmapCount, 1, name + ": drawn small in the list too");
                foreach (var shape in new[] { 1f, 1.7f, 2.2f })
                {
                    var part = FleetPictures.Close(name, shape);
                    Assert.GreaterOrEqual(part.xMin, 0f, name);
                    Assert.GreaterOrEqual(part.yMin, 0f, name);
                    Assert.LessOrEqual(part.xMax, 1.0001f, name);
                    Assert.LessOrEqual(part.yMax, 1.0001f, name);
                    Assert.AreEqual(shape, part.width * FleetPictures.Width / (part.height * FleetPictures.Height), 0.01f, name + ": not stretched");
                }

                foreach (var shape in new[] { 1.6f, 2.6f, 3.2f })
                {
                    var band = FleetPictures.Band(name, shape);
                    Assert.GreaterOrEqual(band.yMin, 0f, name);
                    Assert.LessOrEqual(band.yMax, 1.0001f, name);
                    if (shape > 2f)
                        Assert.AreEqual(shape, FleetPictures.Width / (band.height * FleetPictures.Height), 0.01f, name + ": the band is not stretched");
                }
            }

            Assert.AreEqual(FleetPictures.Road, FleetPictures.Of(MapFleetKind.Truck, MapFleetDuty.OnDelivery));
            Assert.AreEqual(FleetPictures.Dock, FleetPictures.Of(MapFleetKind.Truck, MapFleetDuty.Active));
            Assert.AreEqual(FleetPictures.Parked, FleetPictures.Of(MapFleetKind.Truck, MapFleetDuty.Idle));
            Assert.AreEqual(FleetPictures.Service, FleetPictures.Of(MapFleetKind.Truck, MapFleetDuty.Maintenance));
            Assert.AreEqual(FleetPictures.Parked, FleetPictures.Of(MapFleetKind.Truck, MapFleetDuty.Unknown), "what is not known is not shown as something");
            Assert.AreEqual(FleetPictures.SeatRoad, FleetPictures.Of(MapFleetKind.Driver, MapFleetDuty.OnDelivery));
            Assert.AreEqual(FleetPictures.SeatYard, FleetPictures.Of(MapFleetKind.Driver, MapFleetDuty.Idle));
            Assert.AreEqual(FleetPictures.Trailer, FleetPictures.Of(MapFleetKind.Trailer, MapFleetDuty.Idle));
            Assert.AreEqual(FleetPictures.Road, FleetPictures.Of(MapFleetKind.Trailer, MapFleetDuty.OnDelivery));
        }

        [Test]
        public void TheDetailsWords_KeepClearOfOneAnother_InEveryLanguage()
        {
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            MapFleetStore.ClearOverride();
            string[] ids = { MapFleetDemo.TruckOnDelivery, MapFleetDemo.TruckLoading, MapFleetDemo.TruckMaintenance, MapFleetDemo.DriverOnDelivery, MapFleetDemo.DriverIdle, MapFleetDemo.Trailer };
            foreach (var panel in Panels)
            {
                var view = Attach(panel);
                foreach (var language in new[] { "tr", "en", "de" })
                {
                    Assert.IsTrue(LocaleService.TrySelect(language));
                    view.Refresh();
                    foreach (var id in ids)
                    {
                        view.Select(id);
                        var where = panel + " " + language + " " + id;
                        Assert.IsTrue(view.DetailPictureVisible, where);
                        Assert.IsFalse(view.DetailTextUnderFocus(), where);
                        var detail = Find(view.transform, "FleetDetail");
                        AssertApart(detail, where);
                        for (var i = 0; i < view.ActiveRowCount; i++)
                            Assert.IsFalse(view.RowTitleOverlapsMeta(i), where + " row " + i);
                    }
                }

                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void APlate_IsDrawnAsAPlate_AndANameIsNot()
        {
            MapFleetStore.ClearOverride();
            var view = Attach(Panels[0]);
            view.Select(MapFleetDemo.TruckOnDelivery);
            Assert.IsTrue(view.DetailPictureVisible);
            Assert.IsNotNull(Find(Find(view.transform, "FleetDetail"), "Plate"));
            Assert.IsNotNull(Find(view.transform, "RoadDone"), "a truck on its way has its road line");
            view.Select(MapFleetDemo.TruckIdle);
            Assert.IsTrue(view.DetailPictureVisible);
            Assert.IsNull(Find(view.transform, "RoadDone"));
            view.Select(MapFleetDemo.DriverIdle);
            Assert.IsTrue(view.DetailPictureVisible);
            Assert.IsNull(Find(Find(view.transform, "FleetDetail"), "Plate"));
        }

        MapFleetView Attach(Vector2 panel)
        {
            _root = new GameObject("FleetPictureRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = panel;
            var view = MapFleetView.Attach((RectTransform)_root.transform);
            view.Place(8f, 44f, 14f, 16f, 44f, 1f, true);
            view.Refresh();
            return view;
        }

        static void AssertApart(Transform detail, string where)
        {
            var texts = detail.GetComponentsInChildren<Text>(false);
            var card = Box((RectTransform)detail);
            for (var i = 0; i < texts.Length; i++)
            {
                if (texts[i].text.Length == 0)
                    continue;
                var a = Ink(texts[i]);
                Assert.LessOrEqual(a.xMax, card.xMax + 0.5f, where + " " + texts[i].text);
                Assert.IsFalse(texts[i].text.EndsWith("\u2026"), where + " cut: " + texts[i].text);
                for (var k = i + 1; k < texts.Length; k++)
                {
                    if (texts[k].text.Length == 0)
                        continue;
                    var b = Ink(texts[k]);
                    var x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    var y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    Assert.IsFalse(x > 0.5f && y > 1.5f, where + ": '" + texts[i].text + "' on '" + texts[k].text + "'");
                }
            }
        }

        /// <summary>Where a line's letters stand: its box, as wide as its text.</summary>
        static Rect Ink(Text text)
        {
            var box = Box(text.rectTransform);
            var wide = Mathf.Min(MapTextFit.Width(text, text.text), box.width);
            var high = Mathf.Min(box.height, text.fontSize * 1.1f);
            var x = text.alignment == TextAnchor.MiddleCenter ? box.center.x - wide * 0.5f : text.alignment == TextAnchor.MiddleRight ? box.xMax - wide : box.xMin;
            return new Rect(x, box.center.y - high * 0.5f, wide, high);
        }

        static Rect Box(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }

            return null;
        }
    }
}
