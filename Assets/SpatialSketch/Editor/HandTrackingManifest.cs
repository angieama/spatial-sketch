using System.Xml;

namespace SpatialSketch.Editor
{
    /// <summary>
    /// Quest only offers hand tracking to apps that declare it in their Android manifest.
    /// <see cref="Patch"/> adds the permission and feature if they are missing.
    /// </summary>
    public static class HandTrackingManifest
    {
        public const string AndroidNs = "http://schemas.android.com/apk/res/android";
        public const string Permission = "com.oculus.permission.HAND_TRACKING";
        public const string Feature = "oculus.software.handtracking";

        /// <returns>True if the document was changed.</returns>
        public static bool Patch(XmlDocument doc)
        {
            if (!(doc.SelectSingleNode("/manifest") is XmlElement manifest)) return false;
            var changed = EnsureElement(doc, manifest, "uses-permission", Permission, null);
            changed |= EnsureElement(doc, manifest, "uses-feature", Feature, "false");
            return changed;
        }

        static bool EnsureElement(XmlDocument doc, XmlElement manifest, string tag, string name, string required)
        {
            foreach (XmlNode node in manifest.ChildNodes)
                if (node is XmlElement e && e.Name == tag && e.GetAttribute("name", AndroidNs) == name)
                    return false;

            var element = doc.CreateElement(tag);
            element.SetAttribute("name", AndroidNs, name);
            if (required != null) element.SetAttribute("required", AndroidNs, required);
            manifest.AppendChild(element);
            return true;
        }
    }

#if UNITY_ANDROID
    /// <summary>Runs <see cref="HandTrackingManifest.Patch"/> on the generated Gradle project.</summary>
    public class HandTrackingManifestPostprocessor : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var manifestPath = System.IO.Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!System.IO.File.Exists(manifestPath)) return;
            var doc = new XmlDocument();
            doc.Load(manifestPath);
            if (HandTrackingManifest.Patch(doc))
            {
                doc.Save(manifestPath);
                UnityEngine.Debug.Log("[SpatialSketch] Declared hand tracking in AndroidManifest.xml");
            }
        }
    }
#endif
}
