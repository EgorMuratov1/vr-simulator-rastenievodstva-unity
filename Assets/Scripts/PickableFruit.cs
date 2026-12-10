using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>A ripe fruit stays fixed until a nearby hand selects it. The same object becomes inventory.</summary>
public sealed class PickableFruit : FruitGrab
{
    Plant plant;
    int slot;
    MeshCollider hitBox;
    SphereCollider crownGrip;
    Collider soil;
    Transform pedicel;
    TomatoFruitStem stem;
    Transform pullingHand;
    Vector3 planted, handStart;
    bool detachedDuringGrab;
    bool raspberry;
    Vector3 berryUp;
    const float TomatoPull = .034f;
    const float RootLift = .045f;

    public static void Attach(Plant plant, int slot, Transform source, Vector3 position, Transform pedicel = null)
    {
        var go = new GameObject("Плод на растении " + (slot + 1));
        go.SetActive(false);
        go.transform.position = position;
        go.transform.SetParent(plant.transform, true);

        var visual = Instantiate(source.gameObject, go.transform);
        visual.name = "Плод";
        visual.transform.SetLocalPositionAndRotation(Vector3.zero, source.rotation);
        visual.transform.localScale = source.lossyScale;
        visual.SetActive(true);

        // Native crop parts can still have primitive colliders pending destruction this frame.
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
            Destroy(collider);
        }

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.1f;
        rb.angularDamping = 4f;
        rb.isKinematic = true;
        rb.useGravity = false;
        var hull = Fruit.AddHull(visual, plant.Crop);
        var grab = go.AddComponent<PickableFruit>();
        grab.plant = plant;
        grab.slot = slot;
        grab.pedicel = pedicel;
        grab.raspberry = plant.Crop.Name == "Малина";
        grab.berryUp = source.up;
        grab.hitBox = hull;
        grab.colliders.Add(hull);
        grab.retainTransformParent = false;
        grab.useDynamicAttach = true;
        if (plant.Crop.PulledByTops)
        {
            // The root is buried. The crown above the soil is also a direct-grab target.
            grab.crownGrip = go.AddComponent<SphereCollider>();
            grab.crownGrip.isTrigger = true;
            grab.crownGrip.radius = plant.Crop.Name == "Редис" ? .023f : .031f;
            grab.crownGrip.center = Vector3.up * grab.crownGrip.radius;
            grab.colliders.Add(grab.crownGrip);
            var bed = plant.GetComponentInParent<PlantBed>();
            if (bed != null) grab.soil = bed.transform.Find("Почва")?.GetComponent<Collider>();
        }
        if (pedicel != null || grab.crownGrip != null || grab.raspberry)
        {
            grab.unparentTransformOnGrab = false;
            grab.throwOnDetach = false;
        }
        go.SetActive(true);
        if (grab.soil != null) Physics.IgnoreCollision(hull, grab.soil);
        Physics.IgnoreCollision(hull, plant.GetComponent<CapsuleCollider>());
    }

    public override bool IsSelectableBy(IXRSelectInteractor interactor)
    {
        if (plant != null)
        {
            if (interactor is XRSocketInteractor || !plant.CanPick(slot)) return false;
            if (isSelected && firstInteractorSelecting == interactor) return base.IsSelectableBy(interactor);
            var hand = interactor.transform.position;
            float distance = (hitBox.ClosestPoint(hand) - hand).sqrMagnitude;
            if (crownGrip != null)
                distance = Mathf.Min(distance, (crownGrip.ClosestPoint(hand) - hand).sqrMagnitude);
            if (plant.Crop.Name == "Редис")
            {
                // Reach for the exposed crown. A buried root or a neighbouring rosette cannot start the pull.
                if (hand.y < transform.position.y - .008f ||
                    (crownGrip.ClosestPoint(hand) - hand).sqrMagnitude > .045f * .045f) return false;
            }
            float reach = raspberry ? .039f : .12f;
            if (distance > reach * reach) return false;
        }
        return base.IsSelectableBy(interactor);
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        if (plant != null && plant.CanPick(slot))
        {
            if (pedicel == null && crownGrip == null && !raspberry) Pick();
            else
            {
                pullingHand = args.interactorObject.transform;
                handStart = pullingHand.position;
                planted = transform.position;
                trackPosition = trackRotation = false;
                if (pedicel != null)
                {
                    if (stem == null) stem = pedicel.gameObject.AddComponent<TomatoFruitStem>();
                    stem.Hold(planted);
                }
            }
        }
        base.OnSelectEntering(args);
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
    {
        base.ProcessInteractable(phase);
        if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || pullingHand == null || plant == null || !plant.CanPick(slot)) return;
        bool liftingRoot = crownGrip != null;
        Vector3 motion = pullingHand.position - handStart;
        Vector3 pull = liftingRoot ? Vector3.up * Mathf.Max(0f, motion.y) : motion;
        // A raspberry slides off sideways or down. Pushing it up into the receptacle does not release it.
        if (raspberry) pull -= berryUp * Mathf.Max(0f, Vector3.Dot(motion, berryUp));
        float distance = raspberry ? .024f : liftingRoot ? RootLift : TomatoPull;
        Vector3 offset = Vector3.ClampMagnitude(pull, distance) * (liftingRoot ? .9f : .76f);
        transform.position = planted + offset;
        if (stem != null) stem.Follow(offset);
        if (pull.sqrMagnitude < distance * distance) return;

        if (stem != null) stem.Release();
        if (liftingRoot) StartCoroutine(CarrotSoilBurst.Scatter(transform, soil != null ? soil.bounds.max.y : planted.y));
        if (firstInteractorSelecting is XRBaseInputInteractor controller)
            controller.SendHapticImpulse(liftingRoot ? .28f : .38f, liftingRoot ? .07f : .045f);
        pullingHand = null;
        detachedDuringGrab = true;
        trackPosition = trackRotation = true;
        throwOnDetach = true;
        Pick();
    }

    void Pick()
    {
        var owner = plant;
        plant = null;
        unparentTransformOnGrab = true;
        transform.SetParent(null, true);
        var fruit = gameObject.AddComponent<Fruit>();
        fruit.Hull = hitBox;
        fruit.CropName = owner.Crop.Name;
        fruit.Price = owner.Stats.PricePerFruit(owner.Crop, owner.Level);
        gameObject.name = "Плод: " + fruit.CropName;
        if (!detachedDuringGrab)
        {
            var rb = GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
        }
        GreenhouseAudio.Play("Pick", transform.position, .55f);
        owner.RecordPick(slot);
        if (soil != null) StartCoroutine(ClearSoilAfterPull());
    }

    protected override void OnSelectExiting(SelectExitEventArgs args)
    {
        if (pullingHand != null)
        {
            pullingHand = null;
            transform.position = planted;
            if (stem != null) stem.Release();
        }
        base.OnSelectExiting(args);
    }

    protected override void SetupRigidbodyDrop(Rigidbody body)
    {
        base.SetupRigidbodyDrop(body);
        if (!detachedDuringGrab) return;
        detachedDuringGrab = false;
        body.isKinematic = false;
        body.useGravity = true;
    }

    System.Collections.IEnumerator ClearSoilAfterPull()
    {
        yield return null;
        while (soil != null && isSelected && hitBox.bounds.Intersects(soil.bounds))
            yield return null;
        if (soil == null) yield break;
        if (hitBox.bounds.Intersects(soil.bounds))
        {
            float clearance = soil.bounds.max.y - hitBox.bounds.min.y + hitBox.contactOffset;
            var body = GetComponent<Rigidbody>();
            body.position += Vector3.up * clearance;
        }
        Physics.IgnoreCollision(hitBox, soil, false);
        soil = null;
    }
}
