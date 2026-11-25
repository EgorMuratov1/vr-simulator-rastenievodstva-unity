using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SecateurModelSetup
{
    const string PrefabPath = "Assets/Models/Секатор.prefab";
    const string ToolName = "Инструмент: секатор";

    public static void Apply()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        ReplaceInScene(prefab);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Секатор: модель пересобрана и заменена в сцене.");
    }

    static void ReplaceInScene(GameObject prefab)
    {
        var old = GameObject.Find(ToolName);
        if (old == null)
        {
            Debug.LogWarning("В сцене не найден объект «" + ToolName + "». Сначала выполните «4. Ядро роста».");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = ToolName;
        instance.transform.SetParent(old.transform.parent, true);
        instance.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);

        Undo.RegisterCreatedObjectUndo(instance, "Заменить секатор на модель");
        Undo.DestroyObjectImmediate(old);
    }

}
