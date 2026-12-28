using System.Collections.Generic;
using System.Reflection;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Material Symbols icon set under Resources/Icons and the map icon classes that use it.
    /// </summary>
    public sealed class UiIconsTests
    {
        [Test]
        public void EveryIconName_LoadsACachedSquareSprite()
        {
            var names = IconNames();
            Assert.GreaterOrEqual(names.Count, 29);
            var seen = new HashSet<string>();
            for (var i = 0; i < names.Count; i++)
            {
                var name = names[i];
                Assert.IsTrue(seen.Add(name), "duplicate icon name " + name);
                var sprite = UiIcons.Get(name);
                Assert.IsNotNull(sprite, name);
                Assert.IsNotNull(sprite.texture, name);
                Assert.AreEqual(name, sprite.name);
                Assert.GreaterOrEqual(sprite.texture.width, 48, name);
                Assert.AreEqual(sprite.texture.width, sprite.texture.height, name);
                Assert.AreSame(sprite, UiIcons.Get(name), name + " is cached");
            }
        }

        [Test]
        public void GoldIcon_IsTheOnePieceCoin()
        {
            // "toll" is a coin with a detached sliver at its left that read as a stray "ı" next to "Altın".
            Assert.AreEqual("paid", UiIcons.Gold);
            var sprite = MapHudIcons.Get(MapHudIcons.Coin);
            Assert.IsNotNull(sprite);
            Assert.AreEqual("paid", sprite.name);
            Assert.IsNull(UiIcons.Get("toll"), "the old icon is gone from the set");
        }

        [Test]
        public void MissingNames_ReturnNullSoCallersKeepTheirFallback()
        {
            Assert.IsNull(UiIcons.Get(null));
            Assert.IsNull(UiIcons.Get(string.Empty));
            Assert.IsNull(UiIcons.Get("not_an_icon"));
        }

        [Test]
        public void MapIconClasses_UseTheMaterialIcons()
        {
            Assert.AreSame(UiIcons.Get(UiIcons.Wallet), MapHudIcons.Get(MapHudIcons.Wallet));
            Assert.AreSame(UiIcons.Get(UiIcons.Gold), MapHudIcons.Get(MapHudIcons.Coin));
            Assert.AreSame(UiIcons.Get(UiIcons.Notifications), MapHudIcons.Get(MapHudIcons.Bell));
            Assert.AreSame(UiIcons.Get(UiIcons.Settings), MapHudIcons.Get(MapHudIcons.Gear));
            Assert.AreSame(UiIcons.Get(UiIcons.Add), MapHudIcons.Get(MapHudIcons.Plus));
            // The level badge is a plain disc behind the number: its kind has no icon.
            Assert.IsNull(MapHudIcons.Get(MapHudIcons.Badge));
            Assert.AreEqual(6, MapHudIcons.Count);
            Assert.IsNull(MapHudIcons.Get(-1));
            Assert.IsNull(MapHudIcons.Get(MapHudIcons.Count));

            Assert.AreSame(UiIcons.Get(UiIcons.Map), MapRailIcons.Get(MapRailIcons.Map));
            Assert.AreSame(UiIcons.Get(UiIcons.Truck), MapRailIcons.Get(MapRailIcons.Truck));
            Assert.AreSame(UiIcons.Get(UiIcons.Contracts), MapRailIcons.Get(MapRailIcons.Clipboard));
            Assert.AreSame(UiIcons.Get(UiIcons.Warehouse), MapRailIcons.Get(MapRailIcons.Warehouse));
            Assert.AreSame(UiIcons.Get(UiIcons.Market), MapRailIcons.Get(MapRailIcons.Chart));
            Assert.AreSame(UiIcons.Get(UiIcons.Road), MapRailIcons.Get(MapRailIcons.Road));
            Assert.AreSame(UiIcons.Get(UiIcons.Train), MapRailIcons.Get(MapRailIcons.Train));
            Assert.AreSame(UiIcons.Get(UiIcons.Ship), MapRailIcons.Get(MapRailIcons.Ship));
            Assert.AreSame(UiIcons.Get(UiIcons.Plane), MapRailIcons.Get(MapRailIcons.Plane));
            Assert.AreSame(UiIcons.Get(UiIcons.Company), MapRailIcons.Get(MapRailIcons.Company));
            Assert.AreSame(UiIcons.Get(UiIcons.Lock), MapRailIcons.Get(MapRailIcons.Lock));
            Assert.AreSame(UiIcons.Get(UiIcons.Shop), MapRailIcons.Get(MapRailIcons.Shop));
            Assert.AreEqual(12, MapRailIcons.Count);
            Assert.IsNull(MapRailIcons.Get(-1));
            Assert.IsNull(MapRailIcons.Get(MapRailIcons.Count));

            Assert.AreSame(UiIcons.Get(UiIcons.Close), MapPanelIcons.Get(MapPanelIcons.Close));
            Assert.AreSame(UiIcons.Get(UiIcons.Collapse), MapPanelIcons.Get(MapPanelIcons.Collapse));
            Assert.AreSame(UiIcons.Get(UiIcons.Expand), MapPanelIcons.Get(MapPanelIcons.Expand));
            Assert.AreEqual(3, MapPanelIcons.Count);
            Assert.IsNull(MapPanelIcons.Get(-1));
            Assert.IsNull(MapPanelIcons.Get(MapPanelIcons.Count));

            Assert.AreSame(UiIcons.Get(UiIcons.Globe), MapHudGlyphs.Get(MapHudGlyphs.World));
            Assert.AreSame(UiIcons.Get(UiIcons.Pin), MapHudGlyphs.Get(MapHudGlyphs.Turkey));
            Assert.AreSame(UiIcons.Get(UiIcons.ZoomIn), MapHudGlyphs.Get(MapHudGlyphs.ZoomIn));
            Assert.AreSame(UiIcons.Get(UiIcons.ZoomOut), MapHudGlyphs.Get(MapHudGlyphs.ZoomOut));
            Assert.AreSame(UiIcons.Get(UiIcons.Restore), MapHudGlyphs.Get(MapHudGlyphs.Restore));
            Assert.IsNull(MapHudGlyphs.Get(-1));
            Assert.IsNull(MapHudGlyphs.Get(MapHudGlyphs.Restore + 1));

            Assert.AreSame(UiIcons.Get(UiIcons.Globe), MapRegionGlyphs.Globe);
            Assert.AreSame(UiIcons.Get(UiIcons.ChevronDown), MapRegionGlyphs.Chevron);
        }

        [Test]
        public void MapIconClasses_ServeOnlyMaterialSpritesWithoutDrawnFallbacks()
        {
            var names = IconNames();
            for (var kind = 0; kind < MapHudIcons.Count; kind++)
                AssertMaterialOrNull(MapHudIcons.Get(kind), names, "hud " + kind, kind != MapHudIcons.Badge);
            for (var kind = 0; kind < MapRailIcons.Count; kind++)
                AssertMaterialOrNull(MapRailIcons.Get(kind), names, "rail " + kind, true);
            for (var kind = 0; kind < MapPanelIcons.Count; kind++)
                AssertMaterialOrNull(MapPanelIcons.Get(kind), names, "panel " + kind, true);
            for (var kind = MapHudGlyphs.World; kind <= MapHudGlyphs.Restore; kind++)
                AssertMaterialOrNull(MapHudGlyphs.Get(kind), names, "glyph " + kind, true);
            AssertMaterialOrNull(MapRegionGlyphs.Globe, names, "globe", true);
            AssertMaterialOrNull(MapRegionGlyphs.Chevron, names, "chevron", true);

            // The rounded plates behind controls are shapes, not icons, and stay.
            Assert.IsNotNull(MapHudGlyphs.Rounded());
            Assert.AreSame(MapHudGlyphs.Rounded(), MapHudGlyphs.Rounded());
            Assert.IsFalse(names.Contains(MapHudGlyphs.Rounded().name));
            Assert.IsNotNull(MapRegionGlyphs.Plate);
            Assert.AreSame(MapRegionGlyphs.Plate, MapRegionGlyphs.Plate);
            Assert.IsFalse(names.Contains(MapRegionGlyphs.Plate.name));
        }

        [Test]
        public void MapContextClose_DrawsTheMaterialCloseIcon()
        {
            var root = new GameObject("CloseIconRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            try
            {
                var shell = root.GetComponent<MapCommandShell>();
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                Assert.IsNotNull(shell.CloseButton);
                var mark = shell.CloseButton.transform.Find("Mark");
                Assert.IsNotNull(mark);
                Assert.IsNull(mark.GetComponent<Text>());
                var image = mark.GetComponent<Image>();
                Assert.IsNotNull(image);
                Assert.AreSame(UiIcons.Get(UiIcons.Close), image.sprite);
                Assert.IsFalse(image.raycastTarget);
                var texts = shell.CloseButton.GetComponentsInChildren<Text>(true);
                for (var i = 0; i < texts.Length; i++)
                    StringAssert.DoesNotContain("\u00d7", texts[i].text, texts[i].name);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void AssertMaterialOrNull(Sprite sprite, List<string> names, string label, bool expected)
        {
            if (!expected)
            {
                Assert.IsNull(sprite, label);
                return;
            }

            Assert.IsNotNull(sprite, label);
            Assert.IsTrue(names.Contains(sprite.name), label + " " + sprite.name);
            Assert.AreSame(UiIcons.Get(sprite.name), sprite, label);
        }

        [Test]
        public void TabBar_UsesTheCompanyIconForTheCompanyTab()
        {
            var root = new GameObject("IconTabRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var bar = AppTabBar.Attach((RectTransform)root.transform);
                var expected = new[] { UiIcons.Map, UiIcons.Warehouse, UiIcons.Contracts, UiIcons.Truck, UiIcons.Company, UiIcons.Shop };
                Assert.AreEqual(AppNavigation.TabCount, expected.Length);
                for (var i = 0; i < expected.Length; i++)
                {
                    var icon = bar.TabButton((AppTab)i).transform.Find("Icon").GetComponent<Image>();
                    // The Shop has a painted picture of its own (28 Dec); without its file the icon stands there.
                    var picture = (AppTab)i == AppTab.Shop ? UiPictures.Get(UiPictures.ShopTab) : null;
                    Assert.AreSame(picture != null ? picture : UiIcons.Get(expected[i]), icon.sprite, AppTabBar.TabNames[i]);
                }

                Assert.AreNotSame(UiIcons.Get(UiIcons.Market), bar.TabButton(AppTab.Company).transform.Find("Icon").GetComponent<Image>().sprite);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static List<string> IconNames()
        {
            var names = new List<string>();
            var fields = typeof(UiIcons).GetFields(BindingFlags.Public | BindingFlags.Static);
            for (var i = 0; i < fields.Length; i++)
            {
                var field = fields[i];
                if (field.IsLiteral && !field.IsInitOnly && field.FieldType == typeof(string))
                    names.Add((string)field.GetRawConstantValue());
            }

            return names;
        }
    }
}
