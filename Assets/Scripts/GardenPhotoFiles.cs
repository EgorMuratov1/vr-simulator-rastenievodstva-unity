using System;
using System.IO;
using UnityEngine;

// The line and the book refer to the original print in the active save slot.
internal static class GardenPhotoFiles
{
    internal static string Folder(string slot) => Path.Combine(Application.persistentDataPath, "Photos", slot);

    internal static bool IsPhotoName(string name) => !string.IsNullOrEmpty(name) &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Path.GetFileName(name) == name &&
        name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase);

    internal static GardenPhotoCard ReadPrint(string folder, string name, GardenPhotoCard prefab)
    {
        if (!IsPhotoName(name)) return null;
        string path = Path.Combine(folder, name);
        if (!File.Exists(path)) return null;
        Texture2D texture = null;
        GardenPhotoCard card = null;
        try
        {
            texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!texture.LoadImage(File.ReadAllBytes(path), true)) throw new InvalidDataException(name);
            card = UnityEngine.Object.Instantiate(prefab);
            card.Initialize(texture, null, name);
            texture = null;
            return card;
        }
        catch (Exception error)
        {
            if (card != null) UnityEngine.Object.Destroy(card.gameObject);
            Debug.LogWarning("Не удалось восстановить снимок " + name + ": " + error.Message);
            return null;
        }
        finally { if (texture != null) UnityEngine.Object.Destroy(texture); }
    }

    internal static void WriteLayout(string folder, string manifest, string json)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, manifest);
        string temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, json);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
