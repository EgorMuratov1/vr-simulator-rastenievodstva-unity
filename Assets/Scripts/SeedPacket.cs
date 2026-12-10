using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Art = GardenUi.Art;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Пакетик с семенами: поднесите его к грядке, чтобы посадить растение.
/// Название должно совпадать с CropCatalog. Купленные в магазине (Consumable) расходуются при посадке.
/// Каждая рука показывает название и редкость своего пакета семян.
/// </summary>
public class SeedPacket : MonoBehaviour
{
    public string CropName = "Огурец";
    public bool Consumable;

    const float LabelHeight = 0.1f;
    const float LabelScale = .00072f;
    CanvasGroup labelOpacity;

    static readonly List<SeedPacket> ActivePackets = new List<SeedPacket>();
    static SeedPacket leftFocus, rightFocus;
    bool HasFocus => this == leftFocus || this == rightFocus;
    static int _focusFrame = -1;
    XRGrabInteractable _grab;
    Transform _label;

    internal static IReadOnlyList<SeedPacket> EnabledPackets => ActivePackets;
    internal bool HeldForSowing
    {
        get
        {
            if (_grab == null || !_grab.isSelected) return false;
            var holders = _grab.interactorsSelecting;
            for (int i = 0; i < holders.Count; i++)
                if (!(holders[i] is XRSocketInteractor)) return true;
            return false;
        }
    }

    public static SeedPacket LoadPrefab(string cropName)
    {
        string assetName;
        switch (cropName)
        {
            case "Помидор": assetName = "Tomato"; break;
            case "Морковь": assetName = "Carrot"; break;
            case "Баклажан": assetName = "Eggplant"; break;
            case "Редис": assetName = "Radish"; break;
            case "Картофель": assetName = "Potato"; break;
            case "Свёкла": assetName = "Beet"; break;
            case "Репчатый лук": assetName = "Onion"; break;
            case "Огурец": assetName = "Cucumber"; break;
            case "Кабачок": assetName = "Zucchini"; break;
            case "Капуста белокочанная": assetName = "Cabbage"; break;
            case "Клубника": assetName = "Strawberry"; break;
            case "Болгарский перец": assetName = "BellPepper"; break;
            case "Малина": assetName = "Raspberry"; break;
            case "Голубика": assetName = "Blueberry"; break;
            case "Виноград": assetName = "Grapes"; break;
            case "Ананас": assetName = "Pineapple"; break;
            case "Питахайя": assetName = "DragonFruit"; break;
            case "Манго": assetName = "Mango"; break;
            case "Гранат": assetName = "Pomegranate"; break;
            case "Инжир": assetName = "Fig"; break;
            case "Арбуз": assetName = "Watermelon"; break;
            case "Дыня": assetName = "Melon"; break;
            default: return null;
        }

        var asset = Resources.Load<GameObject>("SeedPackets/" + assetName);
        return asset != null ? asset.GetComponent<SeedPacket>() : null;
    }

    void OnEnable()
    {
        _grab = GetComponent<XRGrabInteractable>();
        ActivePackets.Add(this);
        // Пакетики, сохранённые в старых сценах, могут уже содержать видимую подпись.
        foreach (Transform child in transform)
            if (child.name == "Подпись" || child.name == "Надпись")
                child.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        ActivePackets.Remove(this);
        if (leftFocus == this) leftFocus = null;
        if (rightFocus == this) rightFocus = null;
        if (_label != null) _label.gameObject.SetActive(false);
    }

    struct HandFocus
    {
        public SeedPacket packet;
        bool held;
        float distance;

        public void Consider(SeedPacket candidate, bool selected, Transform hand, SeedPacket previous)
        {
            float d = (hand.position - candidate.transform.position).sqrMagnitude;
            if (packet != null && (held && !selected || held == selected &&
                (d > distance || d == distance && packet == previous))) return;
            packet = candidate;
            held = selected;
            distance = d;
        }
    }

    static void UpdateFocus()
    {
        HandFocus left = default, right = default;
        if (!EnvironmentDebugMenu.BlocksWorldInput)
            foreach (var packet in ActivePackets)
            {
                var grab = packet._grab;
                if (grab == null || !grab.isActiveAndEnabled) continue;
                foreach (var hand in grab.interactorsSelecting)
                    Consider(hand as XRBaseInteractor, packet, true, ref left, ref right);
                foreach (var hand in grab.interactorsHovering)
                    Consider(hand as XRBaseInteractor, packet, false, ref left, ref right);
            }

        var oldLeft = leftFocus;
        var oldRight = rightFocus;
        leftFocus = left.packet;
        rightFocus = right.packet;
        if (oldLeft != null && !oldLeft.HasFocus) oldLeft._label.gameObject.SetActive(false);
        if (oldRight != null && oldRight != oldLeft && !oldRight.HasFocus) oldRight._label.gameObject.SetActive(false);
        if (leftFocus != null) leftFocus.ShowLabel();
        if (rightFocus != null && rightFocus != leftFocus) rightFocus.ShowLabel();
    }

    static void Consider(XRBaseInteractor hand, SeedPacket packet, bool held, ref HandFocus left, ref HandFocus right)
    {
        if (hand == null || hand is XRSocketInteractor) return;
        if (hand.handedness == InteractorHandedness.Left) left.Consider(packet, held, hand.transform, leftFocus);
        else if (hand.handedness == InteractorHandedness.Right) right.Consider(packet, held, hand.transform, rightFocus);
    }

    void ShowLabel()
    {
        if (_label == null)
        {
            BuildLabels();
            labelOpacity.alpha = 0f;
        }
        else if (!_label.gameObject.activeSelf)
        {
            labelOpacity.alpha = 0f;
            _label.gameObject.SetActive(true);
        }
    }

    void LateUpdate()
    {
        if (_focusFrame != Time.frameCount)
        {
            _focusFrame = Time.frameCount;
            UpdateFocus();
        }
        if (!HasFocus) return;
        labelOpacity.alpha = Mathf.MoveTowards(labelOpacity.alpha, 1f, Time.unscaledDeltaTime / .12f);
        Vector3 position = transform.position + Vector3.up * LabelHeight;
        var cam = Camera.main;
        if (cam == null) { _label.position = position; return; }
        var eye = cam.transform;
        var other = this == leftFocus ? rightFocus : leftFocus;
        if (other != null && other != this)
        {
            // Compare angular sizes: two packets at different depths can still overlap in the headset.
            Vector3 a = eye.InverseTransformPoint(position);
            Vector3 b = eye.InverseTransformPoint(other.transform.position + Vector3.up * LabelHeight);
            if (a.z > .02f && b.z > .02f)
            {
                Vector2 size = ((RectTransform)_label).sizeDelta * (LabelScale / a.z);
                Vector2 otherSize = ((RectTransform)other._label).sizeDelta * (LabelScale / b.z);
                if (Mathf.Abs(a.x / a.z - b.x / b.z) < (size.x + otherSize.x) * .5f + .014f)
                {
                    float gap = (size.y + otherSize.y) * .5f + .014f;
                    float difference = a.y / a.z - b.y / b.z;
                    float direction = Mathf.Abs(difference) < .008f ? (this == leftFocus ? 1f : -1f) : Mathf.Sign(difference);
                    position += eye.up * (direction * Mathf.Max(0f, gap - Mathf.Abs(difference)) * .5f * a.z);
                }
            }
        }
        _label.SetPositionAndRotation(position, Quaternion.LookRotation(position - eye.position, Vector3.up));
    }

    /// <summary>Пересоздать надпись. Можно вызвать и в редакторе, и в игре.</summary>
    public void BuildLabels()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (child.name != "Подпись" && child.name != "Надпись") continue;

            if (Application.isPlaying)
            {
                child.SetActive(false);
                Destroy(child);
            }
            else DestroyImmediate(child);
        }

        var crop = CropCatalog.Find(CropName);
        var label = new GameObject("Подпись", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var rect = (RectTransform)label.transform;
        rect.SetParent(transform, false);
        float parentScale = Mathf.Max(.0001f, Mathf.Abs(transform.lossyScale.x));
        rect.localPosition = Vector3.up * (LabelHeight / parentScale);
        rect.localScale = Vector3.one * (LabelScale / parentScale);
        _label = rect;
        label.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        label.GetComponent<Canvas>().sortingOrder = 6;
        label.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        labelOpacity = label.GetComponent<CanvasGroup>();
        GardenUi.Paint(rect, Art.Frame, Color.white);
        GardenUi.Picture(rect, "Семена", 10, 8, 29, 29, Art.Seeds, GardenUi.Mint);
        var title = GardenUi.Label(rect, "Культура", 49, 3, 340, 39, CropName, 24, GardenUi.Ink, bold:true);
        float width = Mathf.Max(150, Mathf.Ceil(title.preferredWidth) + 63);
        title.rectTransform.sizeDelta = new Vector2(width - 55, 39);
        rect.sizeDelta = new Vector2(width, crop == null ? 46 : 68);
        if (crop != null)
            for (int i = 0; i < crop.Tier; i++)
                GardenUi.Picture(rect, "Редкость", 49 + i * 19, 42, 16, 16, Art.Star, GardenUi.Honey);
        label.SetActive(!Application.isPlaying || HasFocus);
    }
}
