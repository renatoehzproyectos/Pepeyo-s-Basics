using System.Runtime.InteropServices;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>Browser bridge (WebGL): file picker, download, IndexedDB flush. No-ops elsewhere.</summary>
    public static class WebFileSystem
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void PepeyoMods_PickZip(string gameObject, string okMethod, string errMethod, int maxBytes);
        [DllImport("__Internal")] private static extern void PepeyoMods_Download(string fileName, byte[] data, int length);
        [DllImport("__Internal")] private static extern void PepeyoMods_Sync();
        [DllImport("__Internal")] private static extern void PepeyoMods_Prompt(string gameObject, string method, string title, string defaultValue);
        [DllImport("__Internal")] private static extern void PepeyoMods_Copy(string text);
        public static void CopyText(string text) => PepeyoMods_Copy(text);
        public static bool HasNativePrompt => true;
        public static void Prompt(string go, string method, string title, string def) => PepeyoMods_Prompt(go, method, title, def ?? "");
        public static void PickZip(string go, string ok, string err, int maxBytes) => PepeyoMods_PickZip(go, ok, err, maxBytes);
        public static void Download(string fileName, byte[] data) => PepeyoMods_Download(fileName, data, data.Length);
        public static void Sync() => PepeyoMods_Sync();
#else
        public static void PickZip(string go, string ok, string err, int maxBytes)
        {
#if UNITY_EDITOR
            var path = UnityEditor.EditorUtility.OpenFilePanel("Import mod (.zip)", "", "zip");
            if (string.IsNullOrEmpty(path)) return;
            var obj = GameObject.Find(go);
            if (obj != null) obj.SendMessage(ok, System.Convert.ToBase64String(System.IO.File.ReadAllBytes(path)));
#else
            var obj = GameObject.Find(go);
            if (obj != null) obj.SendMessage(err, "Importing is only supported in the browser build.");
#endif
        }
        public static void Download(string fileName, byte[] data)
        {
            var path = System.IO.Path.Combine(Application.persistentDataPath, fileName);
            System.IO.File.WriteAllBytes(path, data);
            Debug.Log("[Mods] Exported to " + path);
        }
        public static void CopyText(string text) { GUIUtility.systemCopyBuffer = text; }
        public static bool HasNativePrompt => false;
        public static void Prompt(string go, string method, string title, string def) { }
        public static void Sync() { }
#endif
    }
}
