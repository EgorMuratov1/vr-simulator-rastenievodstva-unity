using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Move the loaded cane by its loose loop until it reaches the loop on the trellis.</summary>
public sealed class RaspberryCaneTie : XRSimpleInteractable
{
    Plant owner;
    Transform cane, guide, knot, hand;
    Quaternion bent;
    Vector3 startHand, startGrip, path, previousGrip;
    SphereCollider grip;
    bool tied;
    Camera dragCamera;
    Vector2 pointerOffset;
    static Material guideMaterial, loopMaterial;
    internal bool MouseDragging => dragCamera != null;

    public static RaspberryCaneTie Attach(Plant plant, Transform stage)
    {
        var cane = stage.Find("Cane");
        var loop = cane.Find("Grip").gameObject;
        loop.SetActive(false);
        var sphere = loop.AddComponent<SphereCollider>();
        // The greenhouse hands ignore triggers when searching for a nearby object.
        sphere.radius = .040f;
        sphere.center = new Vector3(0f, -.009f, -.012f);
        var tie = loop.AddComponent<RaspberryCaneTie>();
        tie.owner = plant;
        tie.cane = cane;
        tie.bent = cane.localRotation;
        tie.guide = stage.Find("TiePoint");
        tie.knot = stage.Find("Knot");
        tie.grip = sphere;
        tie.colliders.Clear();
        tie.colliders.Add(sphere);
        tie.tied = !plant.NeedsAction(CareAction.Tie);
        tie.knot.gameObject.SetActive(tie.tied);
        tie.guide.gameObject.SetActive(!tie.tied);
        if (tie.tied) cane.localRotation = Quaternion.identity;
        else
        {
            if (guideMaterial == null)
                guideMaterial = CropModel.CreateMaterial("Кольцо для подвязки", new Color(.15f,.89f,.85f), .22f, 0f);
            if (loopMaterial == null)
                loopMaterial = CropModel.CreateMaterial("Захват петли", new Color(1f,.68f,.12f), .15f, 0f);
            tie.guide.GetComponent<Renderer>().sharedMaterial = guideMaterial;
            tie.guide.localScale *= 1.4f;
            // Raise the loose end above the leaf in front of this fruiting spur.
            loop.transform.localRotation = Quaternion.Euler(0f,0f,150f);
            loop.transform.localScale *= 1.55f;
            loop.GetComponent<Renderer>().sharedMaterial = loopMaterial;
            loop.SetActive(true);
        }
        return tie;
    }

    public override bool IsSelectableBy(IXRSelectInteractor interactor)
    {
        if (isSelected && firstInteractorSelecting == interactor) return true;
        if (tied || MouseDragging || owner == null || !owner.NeedsAction(CareAction.Tie) || interactor is XRSocketInteractor)
            return false;
        Vector3 point = interactor.transform.position;
        return (grip.ClosestPoint(point) - point).sqrMagnitude <= .10f * .10f && base.IsSelectableBy(interactor);
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        base.OnSelectEntering(args);
        hand = args.interactorObject.transform;
        startHand = hand.position;
        BeginDrag();
    }

    void BeginDrag()
    {
        previousGrip = startGrip = transform.position;
        path = guide.position - startGrip;
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
    {
        base.ProcessInteractable(phase);
        if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || hand == null || tied) return;
        MoveGrip(startGrip + hand.position - startHand);
    }

    void MoveGrip(Vector3 point)
    {
        float progress = Mathf.Clamp01(Vector3.Dot(point - startGrip, path) / path.sqrMagnitude);
        cane.localRotation = Quaternion.Slerp(bent, Quaternion.identity, progress);
        // A fast hand can cross the ring between two frames.
        Vector3 step = point - previousGrip;
        float along = Mathf.Clamp01(Vector3.Dot(guide.position - previousGrip, step) / Mathf.Max(.000001f, step.sqrMagnitude));
        Vector3 nearest = previousGrip + step * along;
        previousGrip = point;
        if ((nearest - guide.position).sqrMagnitude > .062f * .062f) return;
        if (owner == null || !owner.SecureCane()) return;
        tied = true;
        cane.localRotation = Quaternion.identity;
        knot.gameObject.SetActive(true);
        guide.gameObject.SetActive(false);
        if (firstInteractorSelecting is XRBaseInputInteractor controller)
            controller.SendHapticImpulse(.25f, .05f);
        // Keep the selected XRI target registered until the player releases the completed loop.
        GetComponent<Renderer>().enabled = false;
    }

    void LateUpdate()
    {
        if (tied && !isSelected) gameObject.SetActive(false);
        else if (!tied && !isSelected) UpdateMouse();
    }

    // Both the preview and the desktop greenhouse use the same screen-space drag.
    void UpdateMouse()
    {
        var mouse = Mouse.current;
        if (mouse == null || EnvironmentDebugMenu.BlocksWorldInput)
        {
            CancelMouse();
            return;
        }
        Vector2 cursor = mouse.position.ReadValue();
        if (!MouseDragging)
        {
            if (!mouse.leftButton.wasPressedThisFrame) return;
            var eye = Camera.main;
            if (eye == null || eye.stereoEnabled || !eye.pixelRect.Contains(cursor)) return;
            var hits = Physics.RaycastAll(eye.ScreenPointToRay(cursor), 4f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.gameObject == owner.gameObject) continue;
                if (hit.collider != grip) return;
                dragCamera = eye;
                BeginDrag();
                pointerOffset = (Vector2)eye.WorldToScreenPoint(startGrip) - cursor;
                break;
            }
            if (!MouseDragging) return;
        }
        if (!mouse.leftButton.isPressed && !mouse.leftButton.wasReleasedThisFrame)
        {
            CancelMouse();
            return;
        }
        Vector3 from = dragCamera.WorldToScreenPoint(startGrip);
        Vector3 to = dragCamera.WorldToScreenPoint(guide.position);
        Vector2 axis = (Vector2)(to - from);
        Vector2 desired = cursor + pointerOffset;
        float t = Mathf.Clamp01(Vector2.Dot(desired - (Vector2)from, axis) / Mathf.Max(1f, axis.sqrMagnitude));
        // Include the change in depth along the branch, even for an oblique perspective camera.
        MoveGrip(dragCamera.ScreenToWorldPoint(new Vector3(desired.x, desired.y, Mathf.Lerp(from.z, to.z, t))));
        if (tied || mouse.leftButton.wasReleasedThisFrame) CancelMouse();
    }

    void CancelMouse()
    {
        if (MouseDragging && !tied) cane.localRotation = bent;
        dragCamera = null;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) CancelMouse();
    }

    protected override void OnSelectExiting(SelectExitEventArgs args)
    {
        if (!tied && !args.isCanceled && hand != null) MoveGrip(startGrip + hand.position - startHand);
        if (!tied && cane != null) cane.localRotation = bent;
        hand = null;
        base.OnSelectExiting(args);
    }
}
