using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class GardenPhotoCard : XRGrabInteractable
{
    const float RetainedEdge = .004f;
    public bool Detached { get; private set; }

    Rigidbody body;
    BoxCollider paperCollider;
    Collider printer;
    Transform border, image;
    Renderer paperRenderer, imageRenderer;
    Bounds paperBounds, imageBounds;
    Vector3 imageRest;
    MaterialPropertyBlock appearance;
    Texture2D picture;
    bool ready;

    public void Initialize(Texture2D texture, Collider source)
    {
        body = GetComponent<Rigidbody>();
        paperCollider = GetComponent<BoxCollider>();
        printer = source;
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
        body.isKinematic = true;
        paperCollider.enabled = false;
        throwOnDetach = false;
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
        => ready && base.IsSelectableBy(interactor);

    public void ReleaseFromPrinter()
    {
        Detached = true;
        body.isKinematic = false;
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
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
