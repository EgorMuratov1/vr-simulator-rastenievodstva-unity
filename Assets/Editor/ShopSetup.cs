using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Добавляет в сцену объект «Магазин» с доской (создаётся при запуске).</summary>
public static class ShopSetup
{
    [MenuItem("VR Симулятор/7. Магазин (доска семян и мешочков)")]
    public static void Apply()
    {
        var shop = GameObject.Find("Магазин");
        if (shop == null)
        {
            shop = new GameObject("Магазин");
            var beds = Object.FindObjectsByType<PlantBed>(FindObjectsSortMode.None);
            if (beds.Length > 0)
            {
                shop.transform.position = beds[0].transform.position + new Vector3(0f, 1.3f, -1.2f);
            }
            Undo.RegisterCreatedObjectUndo(shop, "Создать магазин");
        }

        if (shop.GetComponent<ShopBoard>() == null)
        {
            Undo.AddComponent<ShopBoard>(shop);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Магазин добавлен в сцену. Передвиньте объект «Магазин» к столу, доска стоит передней стороной к -Z.");
    }
}
