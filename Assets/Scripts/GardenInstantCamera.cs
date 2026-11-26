using System;
using System.IO;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class GardenInstantCamera : XRGrabInteractable
{
    [SerializeField] GameObject printPrefab;
    const float TrackLength = .045f;
    const float WideFov = 58f;
    const float PrintSeconds = .95f;

    Camera lens;
    Renderer display;
    Transform powerKey, shutter, slider, slot;
    Vector3 powerRest, shutterRest, sliderRest;
    Transform leftGrip, rightGrip;
    IXRSelectInteractor slidingHand;
    float initialX, initialZoom, zoom, nextPreview, powerPulse, shutterPulse;
    bool powered, secondaryWasDown;
    RenderTexture preview;
    MaterialPropertyBlock displayState;
    GardenPhotoCard pending;
    float feed;
    bool IsHeld => isSelected;

    protected override void Awake()
    {
        base.Awake();
        leftGrip = transform.Find("LeftGrip");
        rightGrip = transform.Find("RightGrip");
        attachTransform = rightGrip;
        display = transform.Find("Display").GetComponent<Renderer>();
        displayState = new MaterialPropertyBlock();
        powerKey = transform.Find("Power");
        shutter = transform.Find("Shutter");
        slider = transform.Find("Zoom");
        powerRest = powerKey.localPosition;
        shutterRest = shutter.localPosition;
        sliderRest = slider.localPosition;
        slot = transform.Find("PrintSlot");

        lens = transform.Find("Optics").gameObject.AddComponent<Camera>();
        lens.enabled = false;
        lens.stereoTargetEye = StereoTargetEyeMask.None;
        lens.nearClipPlane = .025f;
        lens.farClipPlane = 150f;
        lens.aspect = 4f / 3f;
        lens.allowHDR = false;
        lens.allowMSAA = false;
        lens.fieldOfView = WideFov;
        SetDisplay(Texture2D.blackTexture);

        movementType = XRBaseInteractable.MovementType.VelocityTracking;
        throwOnDetach = false;
        activated.AddListener(OnTrigger);
        selectEntered.AddListener(OnGrab);

        var power = Control(powerKey, new Vector3(.023f,.023f,.017f));
        power.selectEntered.AddListener(_ => TogglePower());
        var button = Control(shutter, new Vector3(.025f,.016f,.024f));
        button.selectEntered.AddListener(_ => TakePhoto());
        var track = Control(transform.Find("ZoomTrack"), new Vector3(.06f,.017f,.017f));
        track.selectEntered.AddListener(StartSlide);
        track.selectExited.AddListener(_ => slidingHand = null);
    }

    XRSimpleInteractable Control(Transform part, Vector3 size)
    {
        var hit = part.gameObject.AddComponent<BoxCollider>();
        hit.size = size;
        // Keep a solid hit surface: the project rays ignore trigger colliders.
        var control = part.gameObject.AddComponent<XRSimpleInteractable>();
        control.selectFilters.Add(new XRSelectFilterDelegate((hand, target) =>
            hand is XRBaseInputInteractor && !interactorsSelecting.Contains(hand)));
        return control;
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        // Choose the physical grip before XR caches the hand-to-object pose.
        var input = args.interactorObject as XRBaseInputInteractor;
        attachTransform = input != null && input.handedness == InteractorHandedness.Left ? leftGrip : rightGrip;
        base.OnSelectEntering(args);
    }

    void OnGrab(SelectEnterEventArgs args) => secondaryWasDown = SecondaryPressed();
    void OnTrigger(ActivateEventArgs args) => TakePhoto();

    bool SecondaryPressed()
    {
        if (!IsHeld || !(interactorsSelecting[0] is XRBaseInputInteractor input)) return false;
        if (input.handedness == InteractorHandedness.None) return false;
        XRNode node = input.handedness == InteractorHandedness.Left ? XRNode.LeftHand : XRNode.RightHand;
        return InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.secondaryButton, out bool down) && down;
    }

    void StartSlide(SelectEnterEventArgs args)
    {
        if (!powered) return;
        slidingHand = args.interactorObject;
        initialX = HandX();
        initialZoom = zoom;
    }

    float HandX() => transform.InverseTransformPoint(slidingHand.transform.position).x;

    void Update()
    {
        bool down = SecondaryPressed();
        if (down && !secondaryWasDown) TogglePower();
        secondaryWasDown = down;
        if (powered && slidingHand != null)
        {
            zoom = Mathf.Clamp01(initialZoom + (HandX() - initialX) / TrackLength);
            slider.localPosition = sliderRest + Vector3.right * (zoom * TrackLength);
            lens.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(WideFov * Mathf.Deg2Rad * .5f) / (1f + 3f * zoom)) * Mathf.Rad2Deg;
        }
        powerKey.localPosition = powerRest + Vector3.forward * (.002f * Pulse(ref powerPulse));
        shutter.localPosition = shutterRest + Vector3.down * (.003f * Pulse(ref shutterPulse));
    }

    static float Pulse(ref float pulse)
    {
        pulse = Mathf.MoveTowards(pulse, 0f, Time.unscaledDeltaTime * 6f);
        return pulse;
    }

    void LateUpdate()
    {
        if (powered && (IsHeld || display.isVisible) && Time.unscaledTime >= nextPreview)
        {
            nextPreview = Time.unscaledTime + 1f / 15f;
            lens.Render();
        }
        if (pending == null) return;
        if (pending.Detached) { pending = null; return; }
        feed = Mathf.Clamp01(feed + Time.unscaledDeltaTime / PrintSeconds);
        // Paper stays in the slot until the second hand pulls it free.
        pending.Follow(slot, feed);
    }

    void SetDisplay(Texture texture)
    {
        displayState.SetTexture("_MainTex", texture);
        display.SetPropertyBlock(displayState);
    }

    public void TogglePower()
    {
        if (!isActiveAndEnabled) return;
        powerPulse = 1f;
        if (powered) { PowerOff(); return; }
        preview = new RenderTexture(480, 360, 16, RenderTextureFormat.ARGB32) {
            name = "Instant camera viewfinder", filterMode = FilterMode.Bilinear,
            dimension = UnityEngine.Rendering.TextureDimension.Tex2D, vrUsage = VRTextureUsage.None
        };
        if (!preview.Create()) { Destroy(preview); preview = null; return; }
        lens.targetTexture = preview;
        powered = true;
        nextPreview = 0;
        SetDisplay(preview);
    }

    void PowerOff()
    {
        powered = false;
        slidingHand = null;
        SetDisplay(Texture2D.blackTexture);
        lens.targetTexture = null;
        if (preview != null) { preview.Release(); Destroy(preview); preview = null; }
    }

    public void TakePhoto()
    {
        if (!isActiveAndEnabled || !powered || (pending != null && !pending.Detached)) return;
        shutterPulse = 1f;
        var previous = RenderTexture.active;
        var capture = RenderTexture.GetTemporary(1024,768,16,RenderTextureFormat.ARGB32);
        Texture2D archival = null, paper = null;
        try
        {
            lens.targetTexture = capture;
            lens.Render();
            archival = ReadFrame(capture);
            var saver = FindAnyObjectByType<GameSaver>();
            string album = saver != null ? saver.PhotoAlbum : "slot_1";
            string folder = Path.Combine(Application.persistentDataPath, "Photos", album);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, GardenClock.Now.ToString("yyyyMMdd-HHmmssfff", System.Globalization.CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".jpg");
            string temp = path + ".tmp";
            try { File.WriteAllBytes(temp, archival.EncodeToJPG(92)); File.Move(temp, path); }
            finally { if (File.Exists(temp)) File.Delete(temp); }

            Graphics.Blit(capture, preview);
            paper = ReadFrame(preview);
            paper.Apply(false, true);
            var card = Instantiate(printPrefab, slot.position, slot.rotation);
            pending = card.GetComponent<GardenPhotoCard>();
            pending.Initialize(paper, GetComponent<BoxCollider>());
            paper = null;
            feed = 0;
            pending.Follow(slot, 0f);
            GreenhouseAudio.Play("Paper", slot.position, .47f);
        }
        catch (Exception e) { Debug.LogError("Не удалось закончить снимок: " + e.Message, this); }
        finally
        {
            lens.targetTexture = preview;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(capture);
            if (archival != null) Destroy(archival);
            if (paper != null) Destroy(paper);
        }
    }

    static Texture2D ReadFrame(RenderTexture frame)
    {
        RenderTexture.active = frame;
        var image = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
        image.Apply(false);
        return image;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (lens != null) PowerOff();
        if (pending != null && !pending.Detached)
        {
            pending.Follow(slot, 1f);
            pending.ReleaseFromPrinter();
            pending = null;
        }
    }
}
