using System;
using System.IO;
using UnityEngine;

// A photo belongs to its album. Only its JPEG name and peg number need to be persisted.
public sealed class GardenPhotoLine : MonoBehaviour
{
    [SerializeField] Transform[] pegs;
    [SerializeField] GardenPhotoCard printPrefab;
    const float SnapRadius = .105f;
    const string Manifest = "photo-line.json";

    [Serializable] sealed class Contents { public string[] photos; }
    GardenPhotoCard[] displayed;
    string folder;

    public void OpenAlbum(string album)
    {
        if (displayed != null)
            foreach (var card in displayed)
                if (card != null) Destroy(card.gameObject);
        displayed = new GardenPhotoCard[pegs.Length];
        folder = GardenPhotoFiles.Folder(album);
        string manifest = Path.Combine(folder, Manifest);
        if (!File.Exists(manifest)) return;
        try
        {
            var names = JsonUtility.FromJson<Contents>(File.ReadAllText(manifest))?.photos;
            if (names == null) return;
            for (int i = 0; i < Mathf.Min(names.Length, pegs.Length); i++)
            {
                var card = GardenPhotoFiles.ReadPrint(folder, names[i], printPrefab);
                if (card != null) Attach(card, i);
            }
        }
        catch (Exception error) { Debug.LogWarning("Не удалось прочитать фотоверёвку: " + error.Message, this); }
    }

    public bool TryHang(GardenPhotoCard card)
    {
        if (displayed == null || !isActiveAndEnabled || !card.Detached || !GardenPhotoFiles.IsPhotoName(card.FileName)) return false;
        int closest = -1;
        float best = SnapRadius * SnapRadius;
        for (int i = 0; i < pegs.Length; i++)
        {
            float distance = (card.TopEdge - pegs[i].position).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            closest = i;
        }
        if (closest < 0 || displayed[closest] != null || !File.Exists(Path.Combine(folder, card.FileName))) return false;
        Attach(card, closest);
        GreenhouseAudio.Play("Paper", pegs[closest].position, .24f);
        SaveLayout();
        return true;
    }

    void Attach(GardenPhotoCard card, int index)
    {
        displayed[index] = card;
        card.Hang(this, pegs[index]);
    }

    public void TakeDown(GardenPhotoCard card)
    {
        if (displayed == null) return;
        int index = Array.IndexOf(displayed, card);
        if (index < 0) return;
        displayed[index] = null;
        SaveLayout();
    }

    void SaveLayout()
    {
        try
        {
            string[] names = new string[displayed.Length];
            for (int i = 0; i < names.Length; i++) names[i] = displayed[i] != null ? displayed[i].FileName : "";
            GardenPhotoFiles.WriteLayout(folder, Manifest, JsonUtility.ToJson(new Contents { photos = names }));
        }
        catch (Exception error) { Debug.LogWarning("Не удалось сохранить фотоверёвку: " + error.Message, this); }
    }
}
