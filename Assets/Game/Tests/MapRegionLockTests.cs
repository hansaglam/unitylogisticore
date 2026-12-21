using System;
using System.IO;
using System.Text;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec (item 1): in the region menu only Türkiye can be chosen; every other region is locked with a
    /// lock and "Yakında", and a tap on it shows "Yakında açılacak" without moving the map. The list scrolls from its
    /// rows. Engine-free checks; the scene checks are in <see cref="MapRegionSelectorTests"/>.
    /// </summary>
    public sealed class MapRegionLockTests
    {
        static readonly string[][] Labels =
        {
            new[] { "Dünya", "Türkiye", "Avrupa", "Asya", "Afrika", "Kuzey Amerika", "Güney Amerika", "Okyanusya" },
            new[] { "World", "Turkey", "Europe", "Asia", "Africa", "North America", "South America", "Oceania" },
            new[] { "Welt", "Türkei", "Europa", "Asien", "Afrika", "Nordamerika", "Südamerika", "Ozeanien" }
        };

        static readonly string[] Soon = { "Yakında", "Soon", "Bald" };

        [Test]
        public void OnlyTurkeyIsOpen()
        {
            Assert.AreEqual(8, MapContent.RegionViews.Length);
            Assert.AreEqual((int)MapScope.Turkey, MapLockedRegions.OpenRegion);
            Assert.AreEqual(MapContent.ViewTurkey, MapContent.RegionViews[MapLockedRegions.OpenRegion]);
            for (var i = 0; i < MapContent.RegionViews.Length; i++)
                Assert.AreEqual(i != 1, MapLockedRegions.IsRegionLocked(i), MapContent.RegionViews[i]);
            Assert.IsFalse(MapLockedRegions.IsRegionLocked(-1));
            Assert.IsFalse(MapLockedRegions.IsRegionLocked(MapContent.RegionViews.Length));
        }

        [Test]
        public void RowTap_TakesTheClickOnly_SoADragAndTheWheelReachTheList()
        {
            var type = typeof(MapRegionRowTap);
            Assert.IsTrue(typeof(IPointerClickHandler).IsAssignableFrom(type));
            Type[] passOn =
            {
                typeof(IScrollHandler), typeof(IDragHandler), typeof(IBeginDragHandler), typeof(IEndDragHandler),
                typeof(IInitializePotentialDragHandler), typeof(IPointerDownHandler), typeof(IPointerUpHandler)
            };
            for (var i = 0; i < passOn.Length; i++)
                Assert.IsFalse(passOn[i].IsAssignableFrom(type), passOn[i].Name);
        }

        [Test]
        public void LockedMenuWidth_HoldsTheLongestNameLockAndTag_AndFitsThePhone()
        {
            var screens = new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f) };
            for (var s = 0; s < screens.Length; s++)
            {
                var type = MapCommandLayout.MenuTypePixels(screens[s].x, screens[s].y);
                var point = MapCommandLayout.PointScale(screens[s].x, screens[s].y);
                for (var l = 0; l < Labels.Length; l++)
                {
                    var at = screens[s] + " " + Soon[l];
                    var plain = MapCommandLayout.RegionMenuWidth(type, point, Labels[l]);
                    var locked = MapCommandLayout.RegionMenuWidth(type, point, Labels[l], Soon[l]);
                    Assert.Greater(locked, plain, at);
                    Assert.AreEqual(plain, MapCommandLayout.RegionMenuWidth(type, point, Labels[l], string.Empty), 0.001f, at);
                    var cluster = type * (MapCommandLayout.RegionLockShare + MapCommandLayout.RegionLockGapShare * 2f)
                        + MapCommandLayout.TextWidth(Soon[l], type * MapCommandLayout.RegionSoonShare);
                    for (var i = 0; i < Labels[l].Length; i++)
                        Assert.GreaterOrEqual(locked, MapCommandLayout.TextWidth(Labels[l][i], type) + cluster + 40f * point - 0.01f, at + " " + Labels[l][i]);
                    Assert.LessOrEqual(locked, screens[s].x - 16f, at);
                    Assert.LessOrEqual(locked, type * 16f + 0.01f, at + " stays a menu, not a panel");
                }
            }
        }

        [Test]
        public void Copy_IsInCodeAndInTheThreeTablesWithTheOwnersWords()
        {
            CollectionAssert.Contains(MapContent.Keys, MapContent.LockedSoonShort);
            CollectionAssert.Contains(MapContent.Keys, MapContent.LockedOpensSoon);
            AssertTable(MapContent.LockedSoonShort, "Soon", "Yakında", "Bald");
            AssertTable(MapContent.LockedOpensSoon, "Opening soon", "Yakında açılacak", "Bald verfügbar");
            // The Europe map tag keeps its own longer copy.
            AssertTable(MapContent.LockedSoon, "Coming soon", "Yakında", "Demnächst");
        }

        internal static void AssertTable(string key, string en, string tr, string de)
        {
            var folder = Path.Combine("Assets", "Game", "Localization", "Tables");
            var shared = File.ReadAllLines(Path.Combine(folder, "Map Shared Data.asset"));
            var at = Array.IndexOf(shared, "    m_Key: " + key);
            Assert.Greater(at, 0, key + " in the shared table");
            var id = shared[at - 1].Trim().Substring("- m_Id: ".Length);
            Assert.AreEqual(en, Localized(Path.Combine(folder, "Map_en.asset"), id), key + " en");
            Assert.AreEqual(tr, Localized(Path.Combine(folder, "Map_tr.asset"), id), key + " tr");
            Assert.AreEqual(de, Localized(Path.Combine(folder, "Map_de.asset"), id), key + " de");
        }

        static string Localized(string path, string id)
        {
            var lines = File.ReadAllLines(path);
            var at = Array.IndexOf(lines, "  - m_Id: " + id);
            Assert.Greater(at, 0, id + " in " + path);
            var line = lines[at + 1].Trim();
            StringAssert.StartsWith("m_Localized: ", line, path);
            return Unquote(line.Substring("m_Localized: ".Length));
        }

        /// <summary>Unity's YAML string: plain, or double-quoted with \xNN, \uNNNN and \" escapes.</summary>
        static string Unquote(string value)
        {
            if (value.Length < 2 || value[0] != '"')
                return value;
            var text = new StringBuilder();
            for (var i = 1; i < value.Length - 1; i++)
            {
                var c = value[i];
                if (c != '\\')
                {
                    text.Append(c);
                    continue;
                }

                var next = value[++i];
                if (next == 'x')
                {
                    text.Append((char)Convert.ToInt32(value.Substring(i + 1, 2), 16));
                    i += 2;
                }
                else if (next == 'u')
                {
                    text.Append((char)Convert.ToInt32(value.Substring(i + 1, 4), 16));
                    i += 4;
                }
                else
                {
                    text.Append(next);
                }
            }

            return text.ToString();
        }
    }
}
