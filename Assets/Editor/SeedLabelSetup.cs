using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Пишет названия культур на пакетиках в открытой сцене (без запуска Play).</summary>
public static class SeedLabelSetup
{
    [MenuItem("VR Симулятор/11. Подписи на пакетиках")]
    public static void Apply()
    {
        var packets = Object.FindObjectsByType<SeedPacket>(FindObjectsSortMode.None);
        foreach (var packet in packets)
        {
            Undo.RegisterFullObjectHierarchyUndo(packet.gameObject, "Подписи на пакетиках");

            // старый пакетик стола назывался «Перец», в каталоге такой культуры нет
            if (packet.CropName == "Перец")
            {
                packet.CropName = "Болгарский перец";
                packet.gameObject.name = "Семена: Болгарский перец";
            }

            packet.BuildLabels();
            EditorUtility.SetDirty(packet.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Подписи на пакетиках: обработано " + packets.Length + ". Если 0 — в сцене нет пакетиков.");
    }
}
