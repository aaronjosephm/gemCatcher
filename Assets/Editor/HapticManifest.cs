using System.IO;
using System.Xml.Linq;

// Direct AndroidJavaObject vibrator calls are invisible to Unity's permission detection.
#if UNITY_ANDROID
public sealed class HapticManifest : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 0;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        var xml = XDocument.Load(manifest);
        if (VibrationPermission.Ensure(xml.Root)) xml.Save(manifest);
    }
}
#endif

internal static class VibrationPermission
{
    internal static bool Ensure(XElement manifest)
    {
        XName name = XNamespace.Get("http://schemas.android.com/apk/res/android") + "name";
        const string permission = "android.permission.VIBRATE";
        foreach (var entry in manifest.Elements("uses-permission"))
            if ((string)entry.Attribute(name) == permission) return false;
        manifest.AddFirst(new XElement("uses-permission", new XAttribute(name, permission)));
        return true;
    }
}
