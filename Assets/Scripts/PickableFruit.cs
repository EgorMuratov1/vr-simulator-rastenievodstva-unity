using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>A ripe fruit stays fixed until a nearby hand selects it. The same object becomes inventory.</summary>
public sealed class PickableFruit : XRGrabInteractable
{
    Plant plant;
    int slot;
    MeshCollider hitBox;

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
        go.SetActive(true);
        Physics.IgnoreCollision(hull, plant.GetComponent<CapsuleCollider>());
    }

    public override bool IsSelectableBy(IXRSelectInteractor interactor)
    {
        if (plant != null)
        {
            if (interactor is XRSocketInteractor || !plant.CanPick(slot)) return false;
            var hand = interactor.transform.position;
            if ((hitBox.ClosestPoint(hand) - hand).sqrMagnitude > 0.12f * 0.12f) return false;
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
            owner.RecordPick(slot);
        }
        base.OnSelectEntering(args);
    }
}
