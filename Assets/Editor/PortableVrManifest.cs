using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEditor.Build;

public sealed class PortableVrManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 10000;

    public void OnPostGenerateGradleAndroidProject(string gradleProject)
    {
        var path = Path.Combine(gradleProject, "src", "main", "AndroidManifest.xml");
        var doc = XDocument.Load(path);
        XNamespace android = "http://schemas.android.com/apk/res/android";
        var app = doc.Root.Element("application");
        var filters = app.Elements("activity").SelectMany(a => a.Elements("intent-filter"))
            .Where(f => f.Elements("action").Any(a => (string)a.Attribute(android + "name") == "android.intent.action.MAIN")).ToList();
        if (filters.Count == 0)
            throw new BuildFailedException("No launch activity in " + path);
        foreach (var filter in filters)
        {
            foreach (var name in new[] { "org.khronos.openxr.intent.category.IMMERSIVE_HMD", "com.oculus.intent.category.VR" })
                if (!filter.Elements("category").Any(c => (string)c.Attribute(android + "name") == name))
                    filter.Add(new XElement("category", new XAttribute(android + "name", name)));
        }
        var picoType = app.Elements("meta-data").FirstOrDefault(e => (string)e.Attribute(android + "name") == "pvr.app.type");
        if (picoType == null)
            app.Add(new XElement("meta-data", new XAttribute(android + "name", "pvr.app.type"), new XAttribute(android + "value", "vr")));
        doc.Save(path);
    }
}