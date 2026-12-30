using System;
using System.IO;
using System.Text.RegularExpressions;
using LogistiCore.Backend;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Connects this computer's editor and builds to the live server, and takes the connection away again. The values
    /// come from the two Firebase files the owner puts under Assets (both gitignored) and go only into the gitignored
    /// <see cref="ClientEnvironmentAssetSetup.LocalAssetPath"/>. All or nothing: when anything is missing or the two
    /// files do not belong together, nothing is written. The project id is shown to the owner in the question, never
    /// logged; no other value is shown at all.
    /// </summary>
    public static class LiveEnvironmentMenu
    {
        internal const string PlistName = "GoogleService-Info.plist";
        internal const string ServicesName = "google-services.json";
        const string Title = "Canlı sunucu";

        static readonly Regex ApiKeyShape = new Regex("^AIza[0-9A-Za-z_-]{35}$", RegexOptions.CultureInvariant);

        internal struct LiveValues
        {
            public string ProjectId;
            public string SenderId;
            public string IosAppId;
            public string IosApiKey;
            public string AndroidAppId;
            public string AndroidApiKey;
        }

#pragma warning disable 649 // JsonUtility fills these
        [Serializable]
        sealed class Services
        {
            public ProjectInfo project_info;
            public Client[] client;
        }

        [Serializable]
        sealed class ProjectInfo
        {
            public string project_number;
            public string project_id;
        }

        [Serializable]
        sealed class Client
        {
            public ClientInfo client_info;
            public ApiKey[] api_key;
        }

        [Serializable]
        sealed class ClientInfo
        {
            public string mobilesdk_app_id;
            public AndroidInfo android_client_info;
        }

        [Serializable]
        sealed class AndroidInfo
        {
            public string package_name;
        }

        [Serializable]
        sealed class ApiKey
        {
            public string current_key;
        }
#pragma warning restore 649

        [MenuItem("LogistiCore/Backend/Connect To Live Server")]
        static void ConnectFromMenu()
        {
            if (InPlayMode())
                return;
            var problem = Connect(
                "Assets",
                ClientEnvironmentAssetSetup.LocalAssetPath,
                PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS),
                PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android),
                projectId => EditorUtility.DisplayDialog(Title,
                    "Proje: " + projectId + "\n\nBundan sonra bu bilgisayarda Play'e basmak ve buradan alınan her sürüm " +
                    "GERÇEK sunucuya bağlanır ve gerçek kayıt oluşturur.\n\nBağlansın mı?",
                    "Bağlan", "Vazgeç"));
            if (problem == null)
                return;
            if (problem.Length > 0)
            {
                EditorUtility.DisplayDialog(Title, "Bağlanmadı, hiçbir şey değişmedi.\n\n" + problem, "Tamam");
                return;
            }

            ClientEnvironmentAssetSetup.ShowActiveEnvironment();
            EditorUtility.DisplayDialog(Title,
                "Bağlandı. İşin bitince:\nLogistiCore > Backend > Disconnect From Live Server", "Tamam");
        }

        [MenuItem("LogistiCore/Backend/Disconnect From Live Server")]
        static void DisconnectFromMenu()
        {
            if (InPlayMode())
                return;
            var changed = Disconnect(ClientEnvironmentAssetSetup.LocalAssetPath);
            ClientEnvironmentAssetSetup.ShowActiveEnvironment();
            EditorUtility.DisplayDialog(Title,
                changed ? "Bağlantı kapatıldı. Play artık hiçbir sunucuya bağlanmaz." : "Canlı bağlantı zaten kapalıydı.", "Tamam");
        }

        static bool InPlayMode()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                return false;
            EditorUtility.DisplayDialog(Title, "Önce Play'i durdur.", "Tamam");
            return true;
        }

        /// <summary>
        /// Reads the two files under <paramref name="folder"/>, asks, and writes the local environment. Returns "" when
        /// connected, null when the owner said no, otherwise the reason (never with a value in it).
        /// </summary>
        internal static string Connect(string folder, string assetPath, string iosId, string androidId, Func<string, bool> confirm)
        {
            string plist;
            var problem = ReadOne(folder, PlistName, out plist);
            if (problem.Length > 0)
                return problem;
            string services;
            problem = ReadOne(folder, ServicesName, out services);
            if (problem.Length > 0)
                return problem;

            LiveValues values;
            problem = Read(plist, services, iosId, androidId, out values);
            if (problem.Length > 0)
                return problem;
            if (!confirm(values.ProjectId))
                return null;

            var settings = AssetDatabase.LoadAssetAtPath<ClientEnvironmentSettings>(assetPath);
            var isNew = settings == null;
            if (isNew)
                settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            Fill(settings, values);
            if (isNew)
                AssetDatabase.CreateAsset(settings, assetPath);
            Save(settings);
            return "";
        }

        /// <summary>Turns a live local environment off, keeping its values. False when it was not live.</summary>
        internal static bool Disconnect(string assetPath)
        {
            var settings = AssetDatabase.LoadAssetAtPath<ClientEnvironmentSettings>(assetPath);
            if (settings == null || settings.Environment != ClientBackendEnvironment.Production)
                return false;
            Turn(settings, ClientBackendEnvironment.Unconfigured);
            Save(settings);
            return true;
        }

        /// <summary>
        /// Pure: the live values of this game's own iOS and Android apps, or the reason they cannot be used. The Android
        /// file lists every app of the project, so the one with the game's package name is taken, not the first.
        /// </summary>
        internal static string Read(string plist, string services, string iosId, string androidId, out LiveValues values)
        {
            values = default;
            var ios = GoogleSignInLocalConfig.PlistStrings(plist);
            if (ios.Count == 0)
                return PlistName + " okunamadı; dosya bozuk ya da başka bir dosya.";
            string Of(string key) => ios.TryGetValue(key, out var value) ? value : "";
            if (Of("BUNDLE_ID") != iosId)
                return PlistName + " bu oyunun dosyası değil (BUNDLE_ID farklı).";

            Services android;
            try
            {
                android = JsonUtility.FromJson<Services>(services);
            }
            catch (ArgumentException)
            {
                android = null;
            }

            if (android == null || android.project_info == null || android.client == null)
                return ServicesName + " okunamadı; dosya bozuk ya da başka bir dosya.";
            var app = Array.Find(android.client, client => client?.client_info?.android_client_info?.package_name == androidId);
            if (app == null)
                return ServicesName + " içinde bu oyunun Android uygulaması yok (package_name farklı).";

            var found = new LiveValues
            {
                ProjectId = Of("PROJECT_ID"),
                SenderId = Of("GCM_SENDER_ID"),
                IosAppId = Of("GOOGLE_APP_ID"),
                IosApiKey = Of("API_KEY"),
                AndroidAppId = app.client_info.mobilesdk_app_id ?? "",
                AndroidApiKey = app.api_key != null && app.api_key.Length > 0 ? app.api_key[0].current_key ?? "" : ""
            };
            if (found.ProjectId.Length == 0 || found.ProjectId.StartsWith("demo-", StringComparison.Ordinal))
                return PlistName + " gerçek bir projeye ait değil (PROJECT_ID).";
            if (found.ProjectId != android.project_info.project_id || found.SenderId != android.project_info.project_number)
                return "İki dosya aynı Firebase projesine ait değil.";
            if (!Regex.IsMatch(found.SenderId, "^[0-9]+$"))
                return PlistName + " içinde GCM_SENDER_ID eksik ya da hatalı.";
            if (!Regex.IsMatch(found.IosAppId, "^1:" + found.SenderId + ":ios:[0-9a-f]+$"))
                return PlistName + " içinde GOOGLE_APP_ID eksik ya da hatalı.";
            if (!ApiKeyShape.IsMatch(found.IosApiKey))
                return PlistName + " içinde API_KEY eksik ya da hatalı.";
            if (!Regex.IsMatch(found.AndroidAppId, "^1:" + found.SenderId + ":android:[0-9a-f]+$"))
                return ServicesName + " içinde mobilesdk_app_id eksik ya da hatalı.";
            if (!ApiKeyShape.IsMatch(found.AndroidApiKey))
                return ServicesName + " içinde current_key eksik ya da hatalı.";
            values = found;
            return "";
        }

        internal static void Fill(ClientEnvironmentSettings settings, LiveValues values)
        {
            Turn(settings, ClientBackendEnvironment.Production);
            settings.ConfigureProduction(values.ProjectId, values.IosAppId, values.IosApiKey, values.AndroidAppId, values.AndroidApiKey);
            settings.ConfigureMessaging(values.SenderId);
        }

        /// <summary>Changes only which environment is chosen; a developer's emulator values stay as they were.</summary>
        internal static void Turn(ClientEnvironmentSettings settings, ClientBackendEnvironment environment)
        {
            settings.Configure(environment, settings.ProjectId, settings.AppId, settings.ApiKey, settings.EmulatorHost,
                settings.EmulatorFirestorePort, settings.EmulatorAuthPort, settings.FunctionsEmulatorOrigin, settings.FunctionsRegion);
        }

        /// <summary>Saves this one asset, not whatever else is unsaved in the project.</summary>
        static void Save(ClientEnvironmentSettings settings)
        {
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        static string ReadOne(string folder, string name, out string text)
        {
            text = "";
            var found = Directory.Exists(folder) ? Directory.GetFiles(folder, name, SearchOption.AllDirectories) : Array.Empty<string>();
            if (found.Length == 0)
                return name + " bulunamadı. Dosyayı Assets/Firebase klasörüne koy.";
            if (found.Length > 1)
                return name + " Assets altında " + found.Length + " yerde var. Yalnız Assets/Firebase içindeki kalsın.";
            text = File.ReadAllText(found[0]);
            return "";
        }
    }
}
