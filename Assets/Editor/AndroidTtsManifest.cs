#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

/// <summary>
/// Android 11+ hides other apps' services unless the manifest lists them in &lt;queries&gt;; without the
/// TTS_SERVICE entry the TextToSpeech engine never starts and the voice stays silent.
/// Adds it to the generated Gradle project's manifest on every build.
/// </summary>
public class AndroidTtsManifest : IPostGenerateGradleAndroidProject
{
    const string AndroidNs = "http://schemas.android.com/apk/res/android";
    const string TtsAction = "android.intent.action.TTS_SERVICE";

    public int callbackOrder => 0;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        if (!File.Exists(manifest)) return;

        var doc = new XmlDocument();
        doc.Load(manifest);
        var root = doc.DocumentElement;
        if (root == null || doc.InnerXml.Contains(TtsAction)) return;

        var queries = root.SelectSingleNode("queries") as XmlElement;
        if (queries == null)
        {
            queries = doc.CreateElement("queries");
            root.AppendChild(queries);
        }
        var intent = doc.CreateElement("intent");
        var action = doc.CreateElement("action");
        action.SetAttribute("name", AndroidNs, TtsAction);
        intent.AppendChild(action);
        queries.AppendChild(intent);
        doc.Save(manifest);
    }
}
#endif
