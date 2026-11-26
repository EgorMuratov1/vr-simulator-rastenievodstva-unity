using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>A ripe fruit stays fixed until a nearby hand selects it. The same object becomes inventory.</summary>
public sealed class PickableFruit : FruitGrab
{
    Plant plant;
    int slot;
    MeshCollider hitBox;
    SphereCollider carrotGrip;
    Collider soil;

    public static void Attach(Plant plant, int slot, Transform source, Vector3 position)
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
        var hull = Fruit.AddHull(visual);
        var grab = go.AddComponent<PickableFruit>();
        grab.plant = plant;
        grab.slot = slot;
        grab.hitBox = hull;
        grab.colliders.Add(hull);
        grab.retainTransformParent = false;
        grab.useDynamicAttach = true;
        if (plant.Crop.Name == "Морковь")
        {
            // The root is buried. The crown above the soil is also a direct-grab target.
            grab.carrotGrip = go.AddComponent<SphereCollider>();
            grab.carrotGrip.isTrigger = true;
            grab.carrotGrip.radius = .031f;
            grab.carrotGrip.center = Vector3.up * .031f;
            grab.colliders.Add(grab.carrotGrip);
            var bed = plant.GetComponentInParent<PlantBed>();
            if (bed != null) grab.soil = bed.transform.Find("Почва")?.GetComponent<Collider>();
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
            var hand = interactor.transform.position;
            float distance = (hitBox.ClosestPoint(hand) - hand).sqrMagnitude;
            if (carrotGrip != null)
                distance = Mathf.Min(distance, (carrotGrip.ClosestPoint(hand) - hand).sqrMagnitude);
            if (distance > 0.12f * 0.12f) return false;
        }
        return base.IsSelectableBy(interactor);
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        if (plant != null && plant.CanPick(slot))
        {
            var owner = plant;
            plant = null;
            transform.SetParent(null, true);
            var fruit = gameObject.AddComponent<Fruit>();
            fruit.Hull = hitBox;
            fruit.CropName = owner.Crop.Name;
            fruit.Price = owner.Stats.PricePerFruit(owner.Crop, owner.Level);
            gameObject.name = "Плод: " + fruit.CropName;
            var rb = GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            GreenhouseAudio.Play("Pick", transform.position, .55f);
            owner.RecordPick(slot);
            if (soil != null) StartCoroutine(ClearSoilAfterPull());
        }
        base.OnSelectEntering(args);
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
