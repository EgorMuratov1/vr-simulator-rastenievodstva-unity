using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Глубокая корзинка для плодов на столе. Стенки твёрдые, чтобы плоды не выпадали.</summary>
public static class FruitBasketSetup
{
    const string TableName = "Стол с инвентарём";
    const string BasketName = "Корзинка для плодов";

    // позиция в системе координат стола, у переднего края справа от пакетиков
    static readonly Vector3 BasketPosition = new Vector3(0f, 0.95f, 0.09f);

    public static void Apply()
    {
        var table = GameObject.Find(TableName);
        if (table == null)
        {
            Debug.LogWarning("[Корзинка] Не найден «" + TableName + "». Сначала выполните «8. Теплица».");
            return;
        }

        var old = table.transform.Find(BasketName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var root = new GameObject(BasketName);
        Undo.RegisterCreatedObjectUndo(root, "Корзинка для плодов");
        root.transform.SetParent(table.transform, false);
        root.transform.localPosition = BasketPosition;
        root.AddComponent<FruitBasket>();

        var wicker = Mat("Корзинка_Плетёная", new Color(0.75f, 0.6f, 0.35f));

        // дно и четыре стенки; стенки высотой до FruitBasket.TopY
        const float wall = 0.03f;
        float height = FruitBasket.TopY;
        float outerX = FruitBasket.InnerX + wall;
        float outerZ = FruitBasket.InnerZ + wall;

        AddBox(root.transform, "Дно", new Vector3(0f, FruitBasket.FloorY / 2f, 0f),
            new Vector3(outerX * 2f, FruitBasket.FloorY, outerZ * 2f), wicker);
        AddBox(root.transform, "Стенка левая", new Vector3(-outerX + wall / 2f, height / 2f, 0f),
            new Vector3(wall, height, outerZ * 2f), wicker);
        AddBox(root.transform, "Стенка правая", new Vector3(outerX - wall / 2f, height / 2f, 0f),
            new Vector3(wall, height, outerZ * 2f), wicker);
        AddBox(root.transform, "Стенка передняя", new Vector3(0f, height / 2f, -outerZ + wall / 2f),
            new Vector3(outerX * 2f, height, wall), wicker);
        AddBox(root.transform, "Стенка задняя", new Vector3(0f, height / 2f, outerZ - wall / 2f),
            new Vector3(outerX * 2f, height, wall), wicker);

        GreenhouseSetup.ApplyDecor(root.transform.Find("Дно"), "HarvestCrate");
        foreach (Transform part in root.transform)
            if (part.name.StartsWith("Стенка ")) part.GetComponent<Renderer>().enabled = false;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Корзинка] Корзинка для плодов поставлена на стол.");
    }

    static void AddBox(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    static Material Mat(string name, Color color)
    {
        string path = "Assets/Materials/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            var shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.color = color;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
