using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Захват за любую точку: предмет остаётся в руке так, как его взяли,
/// а не встаёт в руку опорной точкой (из-за этого секатор и лейка «смотрели» одним боком).
/// </summary>
public static class GrabSetup
{
    public static void AnyGrabPoint(XRGrabInteractable grab)
    {
        grab.useDynamicAttach = true;
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = true;
    }

    [MenuItem("VR Симулятор/10. Захват предметов за любую точку")]
    public static void ApplyToScene()
    {
        var grabs = Object.FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
        foreach (var grab in grabs)
        {
            Undo.RecordObject(grab, "Захват за любую точку");
            AnyGrabPoint(grab);
            EditorUtility.SetDirty(grab);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Захват за любую точку: обновлено предметов: " + grabs.Length);
    }
}
