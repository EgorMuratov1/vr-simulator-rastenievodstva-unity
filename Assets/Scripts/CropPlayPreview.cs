#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// This scene uses the same Plant and XRI targets as the greenhouse. Mouse motion drives a virtual hand.
[DefaultExecutionOrder(-200)]
public class CropPlayPreview : MonoBehaviour
{
    public string CropName = "Редис";
    bool Raspberry => CropName == "Малина";
    static readonly string[] BerryStages = { "Семя", "Росток", "Молодые побеги", "Цветение", "Зелёные ягоды", "Спелая малина" };
    static readonly string[] RadishStages = { "Семя", "Семядоли", "Молодая розетка", "Формирование корня", "Налив", "Зрелый редис" };
    Camera eye;
    XRDirectInteractor hand;
    Plant crop;
    Vector3 gripStart;
    Vector2 mouseStart;

    protected void Start()
    {
        eye = Camera.main;
        var controller = new GameObject("Рука для мыши");
        controller.transform.position = Vector3.down;
        var sensor = controller.AddComponent<SphereCollider>();
        sensor.radius = .012f;
        sensor.isTrigger = true;
        hand = controller.AddComponent<XRDirectInteractor>();
        var bed = FindFirstObjectByType<PlantBed>();
        var info = CropCatalog.Find(CropName);
        crop = bed.RestorePlant(info, 0);
        crop.Setup(info);
        crop.AddWater(1f);
        if (Raspberry)
        {
            // The preview has its own instructions. Keep the fruit and tie point visible behind the pointer.
            crop.GetComponent<PlantCard>().enabled = false;
            crop.transform.Find("Карточка").gameObject.SetActive(false);
        }
    }

    protected void Update()
    {
        if (hand == null) return;
        var keyboard = Keyboard.current;
        if (crop != null && !hand.isPerformingManualInteraction && keyboard != null && keyboard.spaceKey.wasPressedThisFrame) NextStage();
        var mouse = Mouse.current;
        if (mouse == null) return;
        var point = mouse.position.ReadValue();

        if (hand.isPerformingManualInteraction)
        {
            // In an orthographic view a given screen displacement always represents the same hand travel.
            float metresPerPixel = 2f * eye.orthographicSize / eye.pixelHeight;
            var delta = (point - mouseStart) * metresPerPixel;
            hand.transform.position = gripStart + eye.transform.right * delta.x + Vector3.up * delta.y;
            if (mouse.leftButton.wasReleasedThisFrame) hand.EndManualInteraction();
        }
        else if (mouse.leftButton.wasPressedThisFrame) BeginPull(point);
    }

    void BeginPull(Vector2 point)
    {
        var hits = Physics.RaycastAll(eye.ScreenPointToRay(point), 3f, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            var target = hit.collider.GetComponentInParent<XRBaseInteractable>();
            if (!(target is GardenPullTarget || target is PickableFruit)) continue;
            hand.transform.position = hit.point;
            if (!target.IsSelectableBy((IXRSelectInteractor)hand)) continue;
            gripStart = hit.point;
            mouseStart = point;
            hand.StartManualInteraction((IXRSelectInteractable)target);
            return;
        }
    }

    void NextStage()
    {
        crop.AddWater(1f);
        foreach (var care in System.Linq.Enumerable.ToArray(crop.PendingCare))
            if (care != CareAction.Thin && care != CareAction.Tie) crop.ApplyCare(care);
        if (!crop.NeedsCare && !crop.IsRipe)
            crop.Advance(4f * crop.Crop.SecondsPerLevel);
    }

    protected void OnGUI()
    {
        float width = Mathf.Min(Screen.width - 16f, 550f);
        var area = new Rect(8, Screen.height - 65, width, 59);
        GUILayout.BeginArea(area, GUI.skin.box);
        if (crop == null || crop.HarvestFinished)
            GUILayout.Label("Урожай собран. Для нового посева перезапусти Play Mode.");
        else
        {
            GUILayout.Label((Raspberry ? BerryStages : RadishStages)[(int)crop.CurrentStage] + "   ·   Уровень " + crop.Level);
            if (crop.NeedsAction(CareAction.Tie))
                GUILayout.Label("Зажми ЛКМ на петле и веди её к бирюзовому кольцу на перекладине.");
            else if (crop.NeedsAction(CareAction.Thin))
                GUILayout.Label("Потяни мышью вверх за маленький всход с двумя листьями. Осталось " + crop.PullsRemaining + ".");
            else if (crop.IsRipe)
                GUILayout.Label((Raspberry ? "Возьми ягоду левой кнопкой и потяни вниз или вбок." :
                    "Зажми левую кнопку у основания ботвы и потяни вверх.") + " Осталось " + crop.Yield().Fruits + ".");
            else
                GUILayout.Label(crop.Level == Plant.MaxLevel ? "Пробел — завершить уход и начать сбор." : "Пробел — выполнить уход и перейти к следующей стадии.");
        }
        GUILayout.EndArea();
    }
}
#endif
