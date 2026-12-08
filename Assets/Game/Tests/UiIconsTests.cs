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
            Assert.GreaterOrEqual(names.Count, 28);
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
            // The level badge is a plain disc, so its drawn fallback stays.
            Assert.IsNotNull(MapHudIcons.Get(MapHudIcons.Badge));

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
            Assert.AreEqual(11, MapRailIcons.Count);
            Assert.IsNull(MapRailIcons.Get(-1));
            Assert.IsNull(MapRailIcons.Get(MapRailIcons.Count));

            Assert.AreSame(UiIcons.Get(UiIcons.Close), MapPanelIcons.Get(MapPanelIcons.Close));
            Assert.AreSame(UiIcons.Get(UiIcons.Collapse), MapPanelIcons.Get(MapPanelIcons.Collapse));
            Assert.AreSame(UiIcons.Get(UiIcons.Expand), MapPanelIcons.Get(MapPanelIcons.Expand));

            Assert.AreSame(UiIcons.Get(UiIcons.Globe), MapHudGlyphs.Get(MapHudGlyphs.World));
            Assert.AreSame(UiIcons.Get(UiIcons.Pin), MapHudGlyphs.Get(MapHudGlyphs.Turkey));
            Assert.AreSame(UiIcons.Get(UiIcons.ZoomIn), MapHudGlyphs.Get(MapHudGlyphs.ZoomIn));
            Assert.AreSame(UiIcons.Get(UiIcons.ZoomOut), MapHudGlyphs.Get(MapHudGlyphs.ZoomOut));
            Assert.AreSame(UiIcons.Get(UiIcons.Restore), MapHudGlyphs.Get(MapHudGlyphs.Restore));

            Assert.AreSame(UiIcons.Get(UiIcons.Globe), MapRegionGlyphs.Globe);
            Assert.AreSame(UiIcons.Get(UiIcons.ChevronDown), MapRegionGlyphs.Chevron);
        }

        [Test]
        public void TabBar_UsesTheCompanyIconForTheCompanyTab()
        {
            var root = new GameObject("IconTabRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var bar = AppTabBar.Attach((RectTransform)root.transform);
                var expected = new[] { UiIcons.Map, UiIcons.Warehouse, UiIcons.Contracts, UiIcons.Truck, UiIcons.Company };
                Assert.AreEqual(AppNavigation.TabCount, expected.Length);
                for (var i = 0; i < expected.Length; i++)
                {
                    var icon = bar.TabButton((AppTab)i).transform.Find("Icon").GetComponent<Image>();
                    Assert.AreSame(UiIcons.Get(expected[i]), icon.sprite, AppTabBar.TabNames[i]);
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
