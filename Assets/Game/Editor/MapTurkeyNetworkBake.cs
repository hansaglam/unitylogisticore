using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// İ2: turns <c>data/geo/tr-cities.json</c> and <c>data/geo/tr-roads.json</c> (ROAD_NETWORK_CONTRACT) into the
    /// C# catalog the map reads (<c>Assets/Game/Map/Generated/MapTurkeyCatalog.cs</c>): the 81 province centres with
    /// their tr/en/de names, plate, region and tier, the junctions, and every road corridor with its polyline.
    /// <para>
    /// Pure and deterministic: no Unity API, invariant culture, input order kept, LF line endings. The same two
    /// files always give the same text, so a test can bake again and compare with the committed file. The menu
    /// (<see cref="MapTurkeyNetworkMenu"/>) writes the text and seeds the city names into the Map tables.
    /// </para>
    /// </summary>
    public static class MapTurkeyNetworkBake
    {
        public const string CitiesJsonPath = "data/geo/tr-cities.json";
        public const string RoadsJsonPath = "data/geo/tr-roads.json";
        public const string OutputPath = "Assets/Game/Map/Generated/MapTurkeyCatalog.cs";
        public const string CitiesVersion = "lc_tr_cities_v1";
        public const string RoadsVersion = "lc_tr_roads_v1";
        public const int CityCount = 81;

        public sealed class City
        {
            public string Id;
            public string Plate;
            public string NameTr;
            public string NameEn;
            public string NameDe;
            public string Region;
            public double Latitude;
            public double Longitude;
            public int Tier;
            public long Population;
            public string LegacyId;
        }

        public sealed class Junction
        {
            public string Id;
            public string Name;
            public double Latitude;
            public double Longitude;
        }

        public sealed class Edge
        {
            public string Id;
            public string A;
            public string B;
            public int LengthKm;
            public bool Motorway;
            public bool MountainPass;
            public bool Estimated;
            public double[] Polyline;
        }

        public sealed class Network
        {
            public readonly List<City> Cities = new List<City>(CityCount);
            public readonly List<Junction> Junctions = new List<Junction>(8);
            public readonly List<Edge> Edges = new List<Edge>(160);
            public string Digest;
        }

        /// <summary>Reads and checks both files. Throws <see cref="FormatException"/> on anything the map can't draw.</summary>
        public static Network Read(string citiesJson, string roadsJson)
        {
            if (citiesJson == null || roadsJson == null)
                throw new FormatException("Both data/geo files are needed.");

            var cities = AsMap(MiniJson.Parse(citiesJson), "tr-cities.json");
            var roads = AsMap(MiniJson.Parse(roadsJson), "tr-roads.json");
            if (Text(cities, "version") != CitiesVersion)
                throw new FormatException("tr-cities.json is not " + CitiesVersion + ".");
            if (Text(roads, "version") != RoadsVersion)
                throw new FormatException("tr-roads.json is not " + RoadsVersion + ".");
            if (Text(roads, "cityCatalogVersion") != CitiesVersion)
                throw new FormatException("tr-roads.json was made for another city catalog.");

            var network = new Network { Digest = Digest(citiesJson, roadsJson) };
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var legacy = new HashSet<string>(StringComparer.Ordinal);
            var rows = AsList(Get(cities, "cities"), "cities");
            for (var i = 0; i < rows.Count; i++)
            {
                var row = AsMap(rows[i], "city");
                var names = AsMap(Get(row, "name"), "city name");
                var city = new City
                {
                    Id = Text(row, "id"),
                    Plate = Text(row, "plate"),
                    NameTr = Text(names, "tr"),
                    NameEn = Text(names, "en"),
                    NameDe = Text(names, "de"),
                    Region = Text(row, "region"),
                    Latitude = Number(row, "lat"),
                    Longitude = Number(row, "lon"),
                    Tier = (int)Number(row, "populationTier"),
                    Population = (long)Number(row, "population"),
                    LegacyId = Get(row, "legacyId") as string ?? ""
                };
                var plate = (i + 1).ToString("00", CultureInfo.InvariantCulture);
                if (city.Plate != plate || !city.Id.StartsWith("tr-" + plate + "-", StringComparison.Ordinal))
                    throw new FormatException("City " + city.Id + " is out of plate order.");
                if (city.Tier < 1 || city.Tier > 4)
                    throw new FormatException("City " + city.Id + " has tier " + city.Tier + ".");
                if (city.NameTr.Length == 0 || city.NameEn.Length == 0 || city.NameDe.Length == 0)
                    throw new FormatException("City " + city.Id + " misses a name.");
                if (!ids.Add(city.Id) || (city.LegacyId.Length > 0 && (!legacy.Add(city.LegacyId) || ids.Contains(city.LegacyId))))
                    throw new FormatException("City id " + city.Id + " is not unique.");
                network.Cities.Add(city);
            }

            if (network.Cities.Count != CityCount)
                throw new FormatException("tr-cities.json has " + network.Cities.Count + " cities, not " + CityCount + ".");

            var junctions = AsList(Get(roads, "junctions"), "junctions");
            for (var i = 0; i < junctions.Count; i++)
            {
                var row = AsMap(junctions[i], "junction");
                var junction = new Junction
                {
                    Id = Text(row, "id"),
                    Name = Text(row, "name"),
                    Latitude = Number(row, "lat"),
                    Longitude = Number(row, "lon")
                };
                if (!ids.Add(junction.Id))
                    throw new FormatException("Junction id " + junction.Id + " is not unique.");
                network.Junctions.Add(junction);
            }

            var edgeIds = new HashSet<string>(StringComparer.Ordinal);
            var edges = AsList(Get(roads, "edges"), "edges");
            for (var i = 0; i < edges.Count; i++)
            {
                var row = AsMap(edges[i], "edge");
                var line = AsList(Get(row, "polyline"), "polyline");
                var points = new double[line.Count * 2];
                for (var p = 0; p < line.Count; p++)
                {
                    var pair = AsList(line[p], "polyline point");
                    if (pair.Count != 2)
                        throw new FormatException("A polyline point is not [lon, lat].");
                    points[p * 2] = AsNumber(pair[0]);
                    points[p * 2 + 1] = AsNumber(pair[1]);
                }

                var edge = new Edge
                {
                    Id = Text(row, "id"),
                    A = Text(row, "a"),
                    B = Text(row, "b"),
                    LengthKm = (int)Number(row, "lengthKm"),
                    Motorway = Get(row, "roadClass") as string == "motorway",
                    MountainPass = Get(row, "mountainPass") is bool pass && pass,
                    Estimated = Get(row, "geometrySource") as string == "estimated_great_circle",
                    Polyline = points
                };
                if (!edgeIds.Add(edge.Id))
                    throw new FormatException("Edge id " + edge.Id + " is not unique.");
                if (!ids.Contains(edge.A) || !ids.Contains(edge.B))
                    throw new FormatException("Edge " + edge.Id + " ends at an unknown node.");
                if (line.Count < 2)
                    throw new FormatException("Edge " + edge.Id + " has fewer than two points.");
                network.Edges.Add(edge);
            }

            return network;
        }

        /// <summary>The C# source of the catalog for the two files.</summary>
        public static string Generate(string citiesJson, string roadsJson)
        {
            return Write(Read(citiesJson, roadsJson));
        }

        public static string Write(Network network)
        {
            var b = new StringBuilder(160 * 1024);
            b.Append("// <auto-generated>\n");
            b.Append("// Baked by LogistiCore/Map/Bake Türkiye Network from data/geo/tr-cities.json (")
                .Append(CitiesVersion).Append(") and data/geo/tr-roads.json (").Append(RoadsVersion).Append(").\n");
            b.Append("// Do not edit: change data/geo and bake again. Sources: Natural Earth (public domain) and\n");
            b.Append("// OpenStreetMap (© OpenStreetMap contributors, ODbL 1.0); see docs/assets-lisanslar.md.\n");
            b.Append("// </auto-generated>\n");
            b.Append("namespace LogistiCore.Map\n{\n");
            b.Append("    public static partial class MapTurkeyCatalog\n    {\n");
            b.Append("        public const string CityCatalogVersion = \"").Append(CitiesVersion).Append("\";\n");
            b.Append("        public const string RoadNetworkVersion = \"").Append(RoadsVersion).Append("\";\n\n");
            b.Append("        /// <summary>SHA-256 of the two source files (line endings as LF).</summary>\n");
            b.Append("        public const string SourceDigest = \"").Append(network.Digest).Append("\";\n\n");

            b.Append("        /// <summary>id, plate, tr, en, de, region, latitude, longitude, tier, population, legacy id. Plate order.</summary>\n");
            b.Append("        internal static MapCity[] CreateCities()\n        {\n            return new[]\n            {\n");
            for (var i = 0; i < network.Cities.Count; i++)
            {
                var c = network.Cities[i];
                b.Append("                new MapCity(")
                    .Append(Quote(c.Id)).Append(", ")
                    .Append(Quote(c.Plate)).Append(", ")
                    .Append(Quote(c.NameTr)).Append(", ")
                    .Append(Quote(c.NameEn)).Append(", ")
                    .Append(Quote(c.NameDe)).Append(", ")
                    .Append(Quote(c.Region)).Append(", ")
                    .Append(Degrees(c.Latitude)).Append("d, ")
                    .Append(Degrees(c.Longitude)).Append("d, ")
                    .Append(c.Tier.ToString(CultureInfo.InvariantCulture)).Append(", ")
                    .Append(c.Population.ToString(CultureInfo.InvariantCulture)).Append(", ")
                    .Append(Quote(c.LegacyId)).Append(i < network.Cities.Count - 1 ? "),\n" : ")\n");
            }

            b.Append("            };\n        }\n\n");

            b.Append("        /// <summary>id, latitude, longitude.</summary>\n");
            b.Append("        internal static MapRoadJunction[] CreateJunctions()\n        {\n            return new[]\n            {\n");
            for (var i = 0; i < network.Junctions.Count; i++)
            {
                var j = network.Junctions[i];
                b.Append("                new MapRoadJunction(")
                    .Append(Quote(j.Id)).Append(", ")
                    .Append(Degrees(j.Latitude)).Append("d, ")
                    .Append(Degrees(j.Longitude)).Append(i < network.Junctions.Count - 1 ? "d),\n" : "d)\n");
            }

            b.Append("            };\n        }\n\n");

            var offset = 0;
            b.Append("        /// <summary>id, a, b, km, motorway, mountain pass, estimated, first point, point count (into <see cref=\"CreatePolyline\"/>).</summary>\n");
            b.Append("        internal static MapRoadEdge[] CreateEdges()\n        {\n            return new[]\n            {\n");
            for (var i = 0; i < network.Edges.Count; i++)
            {
                var e = network.Edges[i];
                var count = e.Polyline.Length / 2;
                b.Append("                new MapRoadEdge(")
                    .Append(Quote(e.Id)).Append(", ")
                    .Append(Quote(e.A)).Append(", ")
                    .Append(Quote(e.B)).Append(", ")
                    .Append(e.LengthKm.ToString(CultureInfo.InvariantCulture)).Append(", ")
                    .Append(e.Motorway ? "true" : "false").Append(", ")
                    .Append(e.MountainPass ? "true" : "false").Append(", ")
                    .Append(e.Estimated ? "true" : "false").Append(", ")
                    .Append(offset.ToString(CultureInfo.InvariantCulture)).Append(", ")
                    .Append(count.ToString(CultureInfo.InvariantCulture)).Append(i < network.Edges.Count - 1 ? "),\n" : ")\n");
                offset += count;
            }

            b.Append("            };\n        }\n\n");

            b.Append("        /// <summary>Corridor polylines, [longitude, latitude] pairs, edge after edge, each from its a end to its b end.</summary>\n");
            b.Append("        internal static float[] CreatePolyline()\n        {\n            return new[]\n            {\n");
            for (var i = 0; i < network.Edges.Count; i++)
            {
                var e = network.Edges[i];
                b.Append("                ");
                for (var p = 0; p < e.Polyline.Length; p++)
                {
                    b.Append(Degrees(e.Polyline[p])).Append('f');
                    var last = i == network.Edges.Count - 1 && p == e.Polyline.Length - 1;
                    if (!last)
                        b.Append(p < e.Polyline.Length - 1 ? ", " : ",");
                }

                b.Append('\n');
            }

            b.Append("            };\n        }\n");
            b.Append("    }\n}\n");
            return b.ToString();
        }

        /// <summary>SHA-256 (lower-case hex) of the two files with CRLF read as LF.</summary>
        public static string Digest(string citiesJson, string roadsJson)
        {
            var text = Normalize(citiesJson) + "\n" + Normalize(roadsJson);
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        static string Normalize(string text)
        {
            return (text ?? "").Replace("\r\n", "\n");
        }

        static string Degrees(double value)
        {
            return value.ToString("0.0####", CultureInfo.InvariantCulture);
        }

        static string Quote(string value)
        {
            var b = new StringBuilder(value.Length + 2);
            b.Append('"');
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c == '"' || c == '\\')
                    b.Append('\\');
                if (c < ' ')
                    throw new FormatException("Control character in a catalog string.");
                b.Append(c);
            }

            b.Append('"');
            return b.ToString();
        }

        static object Get(Dictionary<string, object> map, string key)
        {
            return map.TryGetValue(key, out var value) ? value : null;
        }

        static string Text(Dictionary<string, object> map, string key)
        {
            if (!(Get(map, key) is string text))
                throw new FormatException("Field " + key + " is not text.");
            return text;
        }

        static double Number(Dictionary<string, object> map, string key)
        {
            return AsNumber(Get(map, key));
        }

        static double AsNumber(object value)
        {
            if (!(value is double number) || double.IsNaN(number) || double.IsInfinity(number))
                throw new FormatException("A field is not a number.");
            return number;
        }

        static Dictionary<string, object> AsMap(object value, string what)
        {
            if (!(value is Dictionary<string, object> map))
                throw new FormatException(what + " is not an object.");
            return map;
        }

        static List<object> AsList(object value, string what)
        {
            if (!(value is List<object> list))
                throw new FormatException(what + " is not a list.");
            return list;
        }

        /// <summary>A small strict JSON reader: objects, arrays, strings, numbers (double), true, false, null.</summary>
        public static class MiniJson
        {
            public static object Parse(string json)
            {
                var index = 0;
                var value = ReadValue(json, ref index);
                SkipSpace(json, ref index);
                if (index != json.Length)
                    throw new FormatException("Trailing text after JSON.");
                return value;
            }

            static object ReadValue(string s, ref int i)
            {
                SkipSpace(s, ref i);
                if (i >= s.Length)
                    throw new FormatException("JSON ended early.");
                var c = s[i];
                if (c == '{')
                    return ReadObject(s, ref i);
                if (c == '[')
                    return ReadArray(s, ref i);
                if (c == '"')
                    return ReadString(s, ref i);
                if (Match(s, ref i, "true"))
                    return true;
                if (Match(s, ref i, "false"))
                    return false;
                if (Match(s, ref i, "null"))
                    return null;
                return ReadNumber(s, ref i);
            }

            static Dictionary<string, object> ReadObject(string s, ref int i)
            {
                var map = new Dictionary<string, object>(StringComparer.Ordinal);
                i++;
                SkipSpace(s, ref i);
                if (i < s.Length && s[i] == '}')
                {
                    i++;
                    return map;
                }

                while (true)
                {
                    SkipSpace(s, ref i);
                    if (i >= s.Length || s[i] != '"')
                        throw new FormatException("JSON object key expected.");
                    var key = ReadString(s, ref i);
                    SkipSpace(s, ref i);
                    Expect(s, ref i, ':');
                    map[key] = ReadValue(s, ref i);
                    SkipSpace(s, ref i);
                    if (i < s.Length && s[i] == ',')
                    {
                        i++;
                        continue;
                    }

                    Expect(s, ref i, '}');
                    return map;
                }
            }

            static List<object> ReadArray(string s, ref int i)
            {
                var list = new List<object>();
                i++;
                SkipSpace(s, ref i);
                if (i < s.Length && s[i] == ']')
                {
                    i++;
                    return list;
                }

                while (true)
                {
                    list.Add(ReadValue(s, ref i));
                    SkipSpace(s, ref i);
                    if (i < s.Length && s[i] == ',')
                    {
                        i++;
                        continue;
                    }

                    Expect(s, ref i, ']');
                    return list;
                }
            }

            static string ReadString(string s, ref int i)
            {
                i++;
                var b = new StringBuilder();
                while (i < s.Length)
                {
                    var c = s[i++];
                    if (c == '"')
                        return b.ToString();
                    if (c != '\\')
                    {
                        b.Append(c);
                        continue;
                    }

                    if (i >= s.Length)
                        break;
                    var e = s[i++];
                    switch (e)
                    {
                        case '"': b.Append('"'); break;
                        case '\\': b.Append('\\'); break;
                        case '/': b.Append('/'); break;
                        case 'b': b.Append('\b'); break;
                        case 'f': b.Append('\f'); break;
                        case 'n': b.Append('\n'); break;
                        case 'r': b.Append('\r'); break;
                        case 't': b.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length)
                                throw new FormatException("Short JSON unicode escape.");
                            b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default:
                            throw new FormatException("Bad JSON escape.");
                    }
                }

                throw new FormatException("JSON string not closed.");
            }

            static double ReadNumber(string s, ref int i)
            {
                var start = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0)
                    i++;
                if (start == i)
                    throw new FormatException("Unexpected JSON character.");
                return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            static bool Match(string s, ref int i, string word)
            {
                if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0)
                    return false;
                i += word.Length;
                return true;
            }

            static void Expect(string s, ref int i, char c)
            {
                if (i >= s.Length || s[i] != c)
                    throw new FormatException("JSON '" + c + "' expected.");
                i++;
            }

            static void SkipSpace(string s, ref int i)
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t'))
                    i++;
            }
        }
    }
}
