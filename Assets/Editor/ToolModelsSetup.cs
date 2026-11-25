using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ToolModelsSetup
{
    const string FertilizerName = "Инструмент: удобрение";
    const string SprayerName = "Инструмент: опрыскиватель";

    public static void Apply()
    {
        ReplaceInScene(FertilizerName, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Удобрение.prefab"));
        ReplaceInScene(SprayerName, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Опрыскиватель.prefab"));

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Модели удобрения и опрыскивателя созданы и заменены в сцене.");
    }

    static void ReplaceInScene(string toolName, GameObject prefab)
    {
        var old = GameObject.Find(toolName);
        if (old == null)
        {
            Debug.LogWarning("В сцене не найден объект «" + toolName + "». Сначала выполните «4. Ядро роста».");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = toolName;
        instance.transform.SetParent(old.transform.parent, true);
        instance.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);

        Undo.RegisterCreatedObjectUndo(instance, "Заменить инструмент на модель");
        Undo.DestroyObjectImmediate(old);
    }

}
