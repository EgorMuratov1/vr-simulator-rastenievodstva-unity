using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class GardenPhotoCard : XRGrabInteractable
{
    const float RetainedEdge = .004f;
    public bool Detached { get; private set; }
    public string FileName { get; private set; }
    public Vector3 TopEdge => transform.TransformPoint(Vector3.up * paperBounds.max.y);
    GardenPhotoLine hangingOn;
    GardenPhotoAlbum filedIn;
    LayerMask looseExclusions;
    int looseLayerPriority;

    Rigidbody body;
    RigidbodyInterpolation looseInterpolation;
    BoxCollider paperCollider;
    Collider printer;
    Transform border, image;
    Renderer paperRenderer, imageRenderer;
    Bounds paperBounds, imageBounds;
    Vector3 imageRest;
    MaterialPropertyBlock appearance;
    Texture2D picture;
    bool ready;

    public void Initialize(Texture2D texture, Collider source, string fileName)
    {
        body = GetComponent<Rigidbody>();
        looseInterpolation = body.interpolation;
        paperCollider = GetComponent<BoxCollider>();
        printer = source;
        FileName = fileName;
        border = transform.Find("Border");
        image = transform.Find("Image");
        paperRenderer = border.GetComponent<Renderer>();
        imageRenderer = image.GetComponent<Renderer>();
        paperBounds = paperRenderer.localBounds;
        imageBounds = imageRenderer.localBounds;
        imageRest = image.localPosition;
        picture = texture;
        appearance = new MaterialPropertyBlock();
        appearance.SetTexture("_MainTex", picture);
        ready = Detached = source == null;
        body.isKinematic = true;
        paperCollider.enabled = ready;
        appearance.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, 0f));
        imageRenderer.SetPropertyBlock(appearance);
        throwOnDetach = false;
        retainTransformParent = false;
        useDynamicAttach = true;
    }

    public void Follow(Transform outlet, float progress)
    {
        if (Detached) return;
        float scale = transform.lossyScale.y;
        float length = paperBounds.size.y * scale;
        float travel = Mathf.SmoothStep(0f, length - RetainedEdge, progress);
        transform.SetPositionAndRotation(outlet.position + outlet.up * (travel - paperBounds.max.y * scale), outlet.rotation);
        if (ready) return;

        // Show only paper that has passed the rollers. Its hidden tail would
        // otherwise protrude through the viewfinder side of the shallow case.
        float cut = progress >= 1f ? paperBounds.min.y : paperBounds.max.y - travel / scale;
        Reveal(border, paperRenderer, paperBounds, Vector3.zero, cut);
        float fraction = Reveal(image, imageRenderer, imageBounds, imageRest, cut);
        appearance.SetVector("_MainTex_ST", new Vector4(1f, fraction, 0f, 1f - fraction));
        imageRenderer.SetPropertyBlock(appearance);
        if (progress >= 1f)
        {
            ready = true;
            paperCollider.enabled = true;
            Physics.IgnoreCollision(paperCollider, printer);
        }
    }

    // Keep the leading edge and image features at their printed positions.
    static float Reveal(Transform part, Renderer surface, Bounds bounds, Vector3 rest, float cut)
    {
        float fraction = Mathf.Clamp01((rest.y + bounds.max.y - cut) / bounds.size.y);
        surface.enabled = fraction > 0f;
        part.localScale = new Vector3(1f, fraction, 1f);
        part.localPosition = rest + Vector3.up * (bounds.max.y * (1f - fraction));
        return fraction;
    }

    public override bool IsSelectableBy(IXRSelectInteractor interactor)
        => ready && (filedIn == null || filedIn.CanHandlePrints) && base.IsSelectableBy(interactor);

    public void ReleaseFromPrinter()
    {
        Detached = true;
        body.isKinematic = false;
        body.useGravity = true;
    }

    public void Hang(GardenPhotoLine line, Transform peg)
    {
        hangingOn = line;
        Mount(peg, peg.position - peg.up * (paperBounds.max.y * transform.lossyScale.y));
    }

    internal void FileIn(GardenPhotoAlbum album, Transform pocket)
    {
        filedIn = album;
        // As with fruit in the carrying basket, a filed print is ray-grabbable but exerts no forces.
        looseExclusions = paperCollider.excludeLayers;
        looseLayerPriority = paperCollider.layerOverridePriority;
        paperCollider.layerOverridePriority = 101;
        paperCollider.excludeLayers = ~0;
        Mount(pocket, pocket.position);
        SetFiledAccess(album.CanHandlePrints);
    }

    internal void SetFiledAccess(bool accessible) => paperCollider.enabled = accessible;

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
    {
        base.ProcessInteractable(phase);
        if (filedIn != null && phase != XRInteractionUpdateOrder.UpdatePhase.Late) AlignWithPocket();
    }

    internal void AlignWithPocket()
    {
        // Nested kinematic bodies retain a physics world pose when the player moves or closes the book.
        // Align the query collider and the rendered print to the same pocket after XR updates.
        var pocket = transform.parent;
        Vector3 position = pocket.position;
        Quaternion rotation = pocket.rotation;
        if (body.position != position) body.position = position;
        if (body.rotation != rotation) body.rotation = rotation;
        if (transform.localPosition != Vector3.zero || transform.localRotation != Quaternion.identity)
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    void Mount(Transform anchor, Vector3 position)
    {
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
        body.useGravity = false;
        transform.SetParent(anchor, true);
        Quaternion rotation = anchor.rotation;
        body.position = position;
        body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        SetTargetPose(new Pose(position, rotation));
    }

    protected override void Detach()
    {
        base.Detach();
        if (!Detached || isSelected || hangingOn != null || filedIn != null || !isActiveAndEnabled) return;
        var album = FindAnyObjectByType<GardenPhotoAlbum>();
        if (album != null && album.TryFile(this)) return;
        FindAnyObjectByType<GardenPhotoLine>()?.TryHang(this);
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        if (hangingOn != null || filedIn != null)
        {
            if (hangingOn != null) hangingOn.TakeDown(this);
            if (filedIn != null)
            {
                filedIn.TakeOut(this);
                paperCollider.excludeLayers = looseExclusions;
                paperCollider.layerOverridePriority = looseLayerPriority;
            }
            hangingOn = null;
            filedIn = null;
            transform.SetParent(null, true);
            body.isKinematic = false;
            body.interpolation = looseInterpolation;
            body.useGravity = true;
        }
        if (!Detached) ReleaseFromPrinter();
        base.OnSelectEntering(args);
    }

    void FixedUpdate()
    {
        if (!Detached || printer == null) return;
        if (Physics.ComputePenetration(paperCollider, transform.position, transform.rotation,
            printer, printer.transform.position, printer.transform.rotation, out _, out _)) return;
        Physics.IgnoreCollision(paperCollider, printer, false);
        printer = null;
    }

    protected override void OnDestroy()
    {
        if (picture != null) Destroy(picture);
        base.OnDestroy();
    }
}
