using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Each rigid cover carries one print. Only the current spread is instantiated.
[RequireComponent(typeof(Rigidbody))]
public sealed class GardenPhotoAlbum : XRGrabInteractable
{
    [SerializeField] GardenPhotoCard printPrefab;
    [SerializeField] Transform backCover, spine, frontCover, clasp;
    const float CoverSeconds = .64f;
    [Serializable] sealed class Contents
    {
        public List<string> photos = new List<string>();
        public int page;
        public bool closed;
    }

    const string Manifest = "photo-book.json";
    const int PerPage = 2;
    readonly Transform[] pockets = new Transform[PerPage];
    readonly GardenPhotoCard[] displayed = new GardenPhotoCard[PerPage];
    readonly Transform[] insidePages = new Transform[PerPage];
    BoxCollider frontBody, backBody;
    bool holdingFront;
    Pose heldCoverPose;
    ShopButton previous, next, claspButton;
    Text claspLabel;
    float openness;
    bool pageAccessible;
    int lastToggleFrame = -1;
    internal bool CanHandlePrints => folder != null && !contents.closed && openness >= 1f;
    Text pageNumber;
    Image previousArrow, nextArrow;
    Contents contents = new Contents { closed = true };
    string folder;
    int lastTurnFrame = -1;
    bool layoutDirty;
    int LastPage => (contents.photos.Count + 1) / PerPage;

    protected override void Awake()
    {
        frontBody = frontCover.GetComponent<BoxCollider>();
        backBody = backCover.GetComponent<BoxCollider>();
        base.Awake();
        movementType = MovementType.VelocityTracking;
        useDynamicAttach = true;
        attachEaseInTime = .10f;
        retainTransformParent = false;
        throwOnDetach = false;
        forceGravityOnDetach = false;

        var ink = new Color32(58, 65, 43, 255);
        for (int i = 0; i < PerPage; i++)
        {
            bool left = i == 0;
            float x = left ? -.130f : .130f;
            var page = new GameObject(left ? "Левая страница" : "Правая страница").transform;
            page.SetParent(left ? frontCover : backCover, false);
            insidePages[i] = page;
            var pocket = new GameObject(left ? "Левый карман" : "Правый карман").transform;
            pocket.SetParent(page, false);
            pocket.localPosition = new Vector3(x, .001f, -.0155f);
            pockets[i] = pocket;

            var sheet = PaperCanvas(page, "Надписи", 246, 306, new Vector3(x, 0, -.0177f));
            if (left)
            {
                GardenUi.Label(sheet, "Название", 0, 15, 246, 31, "Фотоальбом", 21, ink, TextAnchor.MiddleCenter, true);
                previous = NavigationKey(page, "Предыдущий разворот", -.214f, -1);
                previousArrow = PageArrow(sheet, 39, true);
            }
            else
            {
                pageNumber = GardenUi.Label(sheet, "Номер разворота", 0, 15, 246, 31, "", 19, ink, TextAnchor.MiddleCenter);
                next = NavigationKey(page, "Следующий разворот", .214f, 1);
                nextArrow = PageArrow(sheet, 207, false);
            }
        }

        var nameplate = PaperCanvas(frontCover, "Титул", 174, 36, new Vector3(-.130f, -.049f, .0105f));
        nameplate.localRotation = Quaternion.Euler(0, 180f, 0);
        GardenUi.Label(nameplate, "Название", 0, 0, 174, 36, "Фотоальбом", 21, ink, TextAnchor.MiddleCenter, true);

        claspButton = BindButton(clasp, new Vector3(.124f, .039f, .017f), ToggleCover);
        var tag = PaperCanvas(clasp, "Застёжка", 114, 28, new Vector3(0, 0, -.008f));
        claspLabel = GardenUi.Label(tag, "Действие", 0, 0, 114, 28, "", 15, GardenUi.Ink, TextAnchor.MiddleCenter, true);
        UpdateNavigation();
        ApplyCoverPose();
        SetPageAccess(false);
    }

    static RectTransform PaperCanvas(Transform parent, string name, float width, float height, Vector3 position)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        var sheet = (RectTransform)go.transform;
        sheet.SetParent(parent, false);
        sheet.sizeDelta = new Vector2(width, height);
        sheet.localPosition = position;
        sheet.localScale = Vector3.one * .001f;
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 5;
        return sheet;
    }

    static Image PageArrow(RectTransform sheet, float centerX, bool back)
    {
        var arrow = GardenUi.Picture(sheet, back ? "Назад" : "Далее", 0, 0, 23, 23, GardenUi.Art.Next, GardenUi.Ink);
        var rect = arrow.rectTransform;
        rect.pivot = Vector2.one * .5f;
        rect.anchoredPosition = new Vector2(centerX, -281);
        if (back) rect.localRotation = Quaternion.Euler(0, 0, 180);
        return arrow;
    }

    ShopButton NavigationKey(Transform page, string caption, float x, int direction)
    {
        var key = new GameObject(caption);
        key.transform.SetParent(page, false);
        key.transform.localPosition = new Vector3(x, -.128f, -.0147f);
        return BindButton(key.transform, new Vector3(.068f, .040f, .011f), () => Turn(direction));
    }

    static ShopButton BindButton(Transform key, Vector3 size, Action press)
    {
        key.gameObject.AddComponent<BoxCollider>().size = size;
        var button = key.gameObject.AddComponent<ShopButton>();
        button.OnPress = press;
        key.gameObject.AddComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => button.Press());
        return button;
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        Vector3 grip = GetAttachTransform(args.interactorObject).position;
        // A closed book is held by its whole thickness. With the leaves apart, keep the gripped one in the palm.
        holdingFront = openness > .05f && (frontBody.ClosestPoint(grip) - grip).sqrMagnitude + .000009f <
            (backBody.ClosestPoint(grip) - grip).sqrMagnitude;
        if (holdingFront)
            heldCoverPose = new Pose(transform.InverseTransformPoint(frontCover.position),
                Quaternion.Inverse(transform.rotation) * frontCover.rotation);
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        holdingFront = false;
    }

    protected override void OnActivated(ActivateEventArgs args)
    {
        base.OnActivated(args);
        if (args.interactorObject is IXRSelectInteractor hand && interactorsSelecting.Contains(hand)) ToggleCover();
    }

    void ToggleCover()
    {
        if (folder == null || EnvironmentDebugMenu.BlocksWorldInput || lastToggleFrame == Time.frameCount) return;
        lastToggleFrame = Time.frameCount;
        contents.closed = !contents.closed;
        claspLabel.text = contents.closed ? "Открыть" : "Закрыть";
        SetPageAccess(CanHandlePrints);
        SaveLayout();
        GreenhouseAudio.Play("Paper", clasp.position, .28f);
    }

    void Update()
    {
        float target = contents.closed ? 0f : 1f;
        if (openness != target)
        {
            openness = Mathf.MoveTowards(openness, target, Time.unscaledDeltaTime / CoverSeconds);
            ApplyCoverPose();
            if (pageAccessible != CanHandlePrints) SetPageAccess(CanHandlePrints);
        }

        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || EnvironmentDebugMenu.BlocksWorldInput) return;
        var eye = Camera.main;
        if (eye == null || eye.stereoEnabled) return;
        if (Physics.Raycast(eye.ScreenPointToRay(mouse.position.ReadValue()), out var hit, 4f, ~0,
            QueryTriggerInteraction.Ignore) && hit.collider.TryGetComponent<ShopButton>(out var key) &&
            (key == previous || key == next || key == claspButton)) key.Press();
    }

    void ApplyCoverPose()
    {
        // A hardback has two long joints. The spine turns a quarter turn and the front cover turns
        // another quarter turn around the other edge of the spine, leaving room for the prints.
        float angle = -90f * Mathf.SmoothStep(0f, 1f, 1f - openness);
        spine.localRotation = frontCover.localRotation = Quaternion.AngleAxis(angle, Vector3.up);
        if (holdingFront)
        {
            var correction = transform.rotation * heldCoverPose.rotation * Quaternion.Inverse(frontCover.rotation);
            Vector3 position = transform.TransformPoint(heldCoverPose.position)
                + correction * (backCover.position - frontCover.position);
            backCover.SetPositionAndRotation(position, correction * backCover.rotation);
        }

        bool visible = openness > 0f;
        for (int i = 0; i < PerPage; i++)
        {
            var page = insidePages[i].gameObject;
            if (page.activeSelf != visible) page.SetActive(visible);
            if (visible && displayed[i] != null) displayed[i].AlignWithPocket();
        }
    }

    void SetPageAccess(bool accessible)
    {
        pageAccessible = accessible;
        previous.GetComponent<BoxCollider>().enabled = accessible;
        next.GetComponent<BoxCollider>().enabled = accessible;
        foreach (var card in displayed)
            if (card != null) card.SetFiledAccess(accessible);
    }

    public void OpenAlbum(string slot)
    {
        if (layoutDirty) SaveLayout();
        folder = GardenPhotoFiles.Folder(slot);
        contents = new Contents { closed = true };
        layoutDirty = false;
        string path = Path.Combine(folder, Manifest);
        try
        {
            if (File.Exists(path)) contents = JsonUtility.FromJson<Contents>(File.ReadAllText(path)) ?? new Contents();
        }
        catch (Exception e) { Debug.LogWarning("Не удалось открыть фотоальбом: " + e.Message, this); }
        if (contents.photos == null) contents.photos = new List<string>();
        for (int i = 0; i < contents.photos.Count; i++)
        {
            string name = contents.photos[i];
            if (!GardenPhotoFiles.IsPhotoName(name) || !File.Exists(Path.Combine(folder, name))) contents.photos[i] = "";
        }
        TrimEmptyTail();
        contents.page = Mathf.Clamp(contents.page, 0, LastPage);
        openness = contents.closed ? 0f : 1f;
        claspLabel.text = contents.closed ? "Открыть" : "Закрыть";
        ApplyCoverPose();
        SetPageAccess(CanHandlePrints);
        ShowPage();
    }

    void Turn(int direction)
    {
        if (!CanHandlePrints || EnvironmentDebugMenu.BlocksWorldInput || lastTurnFrame == Time.frameCount) return;
        int target = Mathf.Clamp(contents.page + direction, 0, LastPage);
        if (target == contents.page) return;
        lastTurnFrame = Time.frameCount;
        contents.page = target;
        ShowPage();
        SaveLayout();
        GreenhouseAudio.Play("Paper", transform.position, .22f);
    }

    void ShowPage()
    {
        for (int i = 0; i < PerPage; i++)
        {
            if (displayed[i] != null)
            {
                displayed[i].gameObject.SetActive(false);
                Destroy(displayed[i].gameObject);
            }
            int index = contents.page * PerPage + i;
            displayed[i] = index < contents.photos.Count ?
                GardenPhotoFiles.ReadPrint(folder, contents.photos[index], printPrefab) : null;
            if (displayed[i] != null) displayed[i].FileIn(this, pockets[i]);
        }
        UpdateNavigation();
    }

    public bool TryFile(GardenPhotoCard card)
    {
        if (!CanHandlePrints || !isActiveAndEnabled || !card.Detached || card.isSelected ||
            !GardenPhotoFiles.IsPhotoName(card.FileName) || contents.photos.Contains(card.FileName) ||
            !File.Exists(Path.Combine(folder, card.FileName))) return false;
        Vector3 point = card.transform.position;
        int slot = (point - pockets[0].position).sqrMagnitude <= (point - pockets[1].position).sqrMagnitude ? 0 : 1;
        Vector3 offset = pockets[slot].InverseTransformPoint(point);
        if (Mathf.Abs(offset.x) > .123f || Mathf.Abs(offset.y) > .105f || offset.z < -.13f ||
            offset.z > .025f || displayed[slot] != null) return false;
        int index = contents.page * PerPage + slot;
        while (contents.photos.Count <= index) contents.photos.Add("");
        contents.photos[index] = card.FileName;
        if (!SaveLayout())
        {
            contents.photos[index] = "";
            TrimEmptyTail();
            return false;
        }
        displayed[slot] = card;
        card.FileIn(this, pockets[slot]);
        UpdateNavigation();
        GreenhouseAudio.Play("Paper", pockets[slot].position, .25f);
        return true;
    }

    internal void TakeOut(GardenPhotoCard card)
    {
        int slot = Array.IndexOf(displayed, card);
        if (slot < 0) return;
        displayed[slot] = null;
        contents.photos[contents.page * PerPage + slot] = "";
        TrimEmptyTail();
        contents.page = Mathf.Min(contents.page, LastPage);
        SaveLayout();
        UpdateNavigation();
    }

    void TrimEmptyTail()
    {
        while (contents.photos.Count > 0 && string.IsNullOrEmpty(contents.photos[contents.photos.Count - 1]))
            contents.photos.RemoveAt(contents.photos.Count - 1);
    }

    void UpdateNavigation()
    {
        pageNumber.text = "Разворот " + (contents.page + 1);
        previousArrow.color = contents.page > 0 ? GardenUi.Ink : GardenUi.Alpha(GardenUi.Ink, .45f);
        nextArrow.color = contents.page < LastPage ? GardenUi.Ink : GardenUi.Alpha(GardenUi.Ink, .45f);
    }

    bool SaveLayout()
    {
        try
        {
            GardenPhotoFiles.WriteLayout(folder, Manifest, JsonUtility.ToJson(contents));
            layoutDirty = false;
            return true;
        }
        catch (Exception e)
        {
            layoutDirty = true;
            Debug.LogWarning("Не удалось сохранить фотоальбом: " + e.Message, this);
            return false;
        }
    }

    void OnApplicationPause(bool paused) { if (paused && layoutDirty) SaveLayout(); }
    protected override void OnDisable()
    {
        if (layoutDirty) SaveLayout();
        base.OnDisable();
    }
}
