using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using LogistiCore.Backend;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// G4 Google (manager, 21 Dec): before every Android or iOS build, writes the gitignored local config
    /// <see cref="GoogleSignInConfig.LocalConfigAssetPath"/> from the Firebase files the owner keeps locally (both
    /// gitignored): <c>GoogleService-Info.plist</c> (CLIENT_ID, REVERSED_CLIENT_ID) and <c>google-services.json</c>
    /// (the OAuth client of type 3, the web client ID). Neither file present, or no IDs in them: the local config is
    /// deleted, so a build never carries a stale ID and Google shows "not available". Logs never contain the IDs.
    /// After an iOS build it adds REVERSED_CLIENT_ID as a URL scheme (Google's sheet returns through it); for the
    /// plugin's own Info.plist step (<c>iOSBuildConfig</c>, order 100), whose committed settings keep the YOUR_
    /// placeholders, it lends the reversed ID to the loaded settings object in memory only (never saved) and puts the
    /// placeholder back right after, so the plugin finds our URL type instead of logging an error.
    /// </summary>
    public sealed class GoogleSignInLocalConfig : IPreprocessBuildWithReport
    {
        const string PluginSettingsResource = "GoogleSignInNativeSettings";
        const string PluginReversedField = "iosReversedClientId";

        static string _lentPlaceholder;
        static UnityEngine.Object _lentSettings;

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.iOS && target != BuildTarget.Android)
                return;
            Write();
        }

        [MenuItem("LogistiCore/Build/Write Google Sign-In Local Config")]
        static void WriteFromMenu()
        {
            Write();
        }

        /// <summary>Writes or deletes the local config; returns what it wrote (empty fields when nothing).</summary>
        internal static GoogleSignInConfig.LocalConfig Write()
        {
            var config = new GoogleSignInConfig.LocalConfig();
            var plist = FindOne("GoogleService-Info.plist");
            if (plist != null)
            {
                var keys = PlistStrings(File.ReadAllText(plist));
                config.iosClientId = Valid(keys, "CLIENT_ID", GoogleSignInConfig.IsClientId);
                config.iosReversedClientId = Valid(keys, "REVERSED_CLIENT_ID", GoogleSignInConfig.IsReversedClientId);
            }

            var services = FindOne("google-services.json");
            if (services != null)
                config.webClientId = WebClientIdOf(File.ReadAllText(services));

            var path = GoogleSignInConfig.LocalConfigAssetPath;
            var any = config.webClientId.Length > 0 || config.iosClientId.Length > 0;
            if (!any)
            {
                if (File.Exists(path))
                    AssetDatabase.DeleteAsset(path);
                Debug.LogWarning("Google sign-in local config: no client IDs found (GoogleService-Info.plist / google-services.json); Google stays unavailable in this build except through Firebase's Android resource.");
                return config;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var json = JsonUtility.ToJson(config, true);
            if (!File.Exists(path) || File.ReadAllText(path) != json)
                File.WriteAllText(path, json);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("Google sign-in local config written (web " + (config.webClientId.Length > 0) + ", iOS " + (config.iosClientId.Length > 0) + ").");
            return config;
        }

        static string Valid(Dictionary<string, string> keys, string key, Func<string, bool> check)
        {
            return keys.TryGetValue(key, out var value) && check(value) ? value : "";
        }

        /// <summary>The single file of that name under Assets (first in path order when several, with a warning).</summary>
        static string FindOne(string fileName)
        {
            if (!Directory.Exists("Assets"))
                return null;
            var found = Directory.GetFiles("Assets", fileName, SearchOption.AllDirectories);
            if (found.Length == 0)
                return null;
            Array.Sort(found, StringComparer.Ordinal);
            if (found.Length > 1)
                Debug.LogWarning("Google sign-in local config: " + found.Length + " copies of " + fileName + " under Assets; using the first in path order.");
            return found[0];
        }

        /// <summary>Pure: the top-level string values of an XML property list (key → string).</summary>
        internal static Dictionary<string, string> PlistStrings(string xml)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(xml))
                return result;
            var document = new XmlDocument { XmlResolver = null };
            try
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
                using (var reader = XmlReader.Create(new StringReader(xml), settings))
                    document.Load(reader);
            }
            catch (XmlException)
            {
                return result;
            }

            var dict = document.SelectSingleNode("/plist/dict");
            if (dict == null)
                return result;
            string key = null;
            foreach (XmlNode node in dict.ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Element)
                    continue;
                if (node.Name == "key")
                {
                    key = node.InnerText;
                    continue;
                }

                if (key != null && node.Name == "string")
                    result[key] = node.InnerText.Trim();
                key = null;
            }

            return result;
        }

        static readonly Regex InnermostObject = new Regex("\\{[^{}]*\\}", RegexOptions.CultureInvariant);
        static readonly Regex WebClientType = new Regex("\"client_type\"\\s*:\\s*3\\s*(,|$)", RegexOptions.CultureInvariant);
        static readonly Regex ClientIdValue = new Regex("\"client_id\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);

        /// <summary>
        /// Pure: the web client ID of google-services.json, the client_id of the first OAuth client of type 3 (the
        /// project-wide web client, the one Firebase turns into default_web_client_id), or "".
        /// </summary>
        internal static string WebClientIdOf(string json)
        {
            if (string.IsNullOrEmpty(json))
                return "";
            foreach (Match match in InnermostObject.Matches(json))
            {
                var body = match.Value.Substring(1, match.Value.Length - 2).Trim();
                if (!WebClientType.IsMatch(body))
                    continue;
                var id = ClientIdValue.Match(body);
                if (id.Success && GoogleSignInConfig.IsClientId(id.Groups[1].Value))
                    return id.Groups[1].Value;
            }

            return "";
        }

        static GoogleSignInConfig.LocalConfig ReadWritten()
        {
            var path = GoogleSignInConfig.LocalConfigAssetPath;
            if (!File.Exists(path))
                return null;
            try
            {
                return JsonUtility.FromJson<GoogleSignInConfig.LocalConfig>(File.ReadAllText(path));
            }
            catch (Exception)
            {
                return null;
            }
        }

        [PostProcessBuild(99)]
        public static void BeforePluginInfoPlist(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS)
                return;
            var config = ReadWritten();
            var reversed = config != null && GoogleSignInConfig.IsReversedClientId(config.iosReversedClientId) ? config.iosReversedClientId : "";
            if (reversed.Length == 0)
                return;
#if UNITY_IOS
            AddUrlScheme(Path.Combine(path, "Info.plist"), reversed);
#endif
            Lend(reversed);
        }

        [PostProcessBuild(101)]
        public static void AfterPluginInfoPlist(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS)
                return;
            GiveBack();
        }

        static FieldInfo PluginField(UnityEngine.Object settings)
        {
            return settings == null ? null : settings.GetType().GetField(PluginReversedField, BindingFlags.Public | BindingFlags.Instance);
        }

        static void Lend(string reversed)
        {
            var settings = Resources.Load(PluginSettingsResource);
            var field = PluginField(settings);
            if (field == null || field.FieldType != typeof(string))
                return;
            _lentSettings = settings;
            _lentPlaceholder = (string)field.GetValue(settings);
            field.SetValue(settings, reversed);
        }

        static void GiveBack()
        {
            var field = PluginField(_lentSettings);
            if (field != null)
                field.SetValue(_lentSettings, _lentPlaceholder);
            _lentSettings = null;
            _lentPlaceholder = null;
        }

#if UNITY_IOS
        /// <summary>Adds the URL type the plugin's own step looks for (CFBundleURLName = the reversed ID).</summary>
        static void AddUrlScheme(string plistPath, string reversed)
        {
            if (!File.Exists(plistPath))
                return;
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            var root = plist.root;
            var types = root.values.ContainsKey("CFBundleURLTypes") ? root["CFBundleURLTypes"].AsArray() : root.CreateArray("CFBundleURLTypes");
            foreach (var item in types.values)
            {
                var dict = item.AsDict();
                if (dict != null && dict.values.ContainsKey("CFBundleURLName") && dict["CFBundleURLName"].AsString() == reversed)
                    return;
            }

            var entry = types.AddDict();
            entry.SetString("CFBundleTypeRole", "Editor");
            entry.SetString("CFBundleURLName", reversed);
            entry.CreateArray("CFBundleURLSchemes").AddString(reversed);
            plist.WriteToFile(plistPath);
        }
#endif
    }
}
