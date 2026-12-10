using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Surplus seedling or broadleaf weed that comes free after an upward pull.</summary>
public sealed class GardenPullTarget : XRSimpleInteractable
{
    public const int Count = 2;
    const float PullDistance = .045f;
    const float Reach = .09f;

    static Mesh weedLeaves;
    static Material weedMaterial;
    Plant plant;
    CareAction action;
    int index;
    Transform hand;
    Vector3 planted, up, handStart, heldOffset;
    Quaternion heldRotation;
    CapsuleCollider grip;
    bool uprooted;

    public static void Create(Plant plant, CareAction action, int index, Vector3 position)
    {
        bool weed = action == CareAction.Weed;
        bool radish = plant.Crop.Name == "Редис";
        var go = new GameObject(weed ? "Сорняк" : "Лишний всход (" + plant.Crop.Name + ")");
        go.SetActive(false);
        go.transform.SetParent(plant.transform, false);
        go.transform.position = position;
        go.transform.localRotation = Quaternion.Euler(0f, 42f + 132f * index, 0f);
        var seedling = Instantiate(Resources.Load<GameObject>(radish ? "RadishStages/Sprout" : "CarrotStages/Sprout"), go.transform, false);
        seedling.transform.localScale = Vector3.one * (radish ? 1f : .48f);
        if (weed)
        {
            // Reuse the seedling's pale taproot, with a distinct low, broad-leaved rosette.
            var leaves = seedling.transform.Find("Tops");
            leaves.GetComponent<MeshFilter>().sharedMesh = WeedMesh();
            if (weedMaterial == null)
                weedMaterial = CropModel.CreateMaterial("Листья сорняка", new Color(.19f,.47f,.31f), .12f, 0f);
            leaves.GetComponent<MeshRenderer>().sharedMaterial = weedMaterial;
        }
        var hull = go.AddComponent<CapsuleCollider>();
        hull.center = Vector3.up * .021f;
        hull.height = .063f;
        hull.radius = .022f;
        var target = go.AddComponent<GardenPullTarget>();
        target.plant = plant;
        target.action = action;
        target.index = index;
        target.grip = hull;
        target.colliders.Clear();
        target.colliders.Add(hull);
        go.SetActive(true);
    }

    public override bool IsSelectableBy(IXRSelectInteractor interactor)
    {
        if (!base.IsSelectableBy(interactor) || interactor is XRSocketInteractor) return false;
        if (isSelected && firstInteractorSelecting == interactor) return true;
        return !uprooted && plant != null && plant.CanPull(action, index) &&
            (grip.ClosestPoint(interactor.transform.position) - interactor.transform.position).sqrMagnitude <= Reach * Reach;
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        base.OnSelectEntering(args);
        hand = args.interactorObject.transform;
        planted = transform.position;
        up = transform.up;
        handStart = hand.position;
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
    {
        base.ProcessInteractable(phase);
        if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || hand == null) return;
        if (uprooted)
        {
            transform.SetPositionAndRotation(hand.TransformPoint(heldOffset), hand.rotation * heldRotation);
            return;
        }
        float lift = Mathf.Clamp(Vector3.Dot(hand.position - handStart, up), 0f, PullDistance);
        transform.position = planted + up * lift;
        if (lift < PullDistance || plant == null || !plant.RecordPull(action, index)) return;

        uprooted = true;
        transform.SetParent(null, true);
        heldOffset = hand.InverseTransformPoint(transform.position);
        heldRotation = Quaternion.Inverse(hand.rotation) * transform.rotation;
        GreenhouseAudio.Play("Pick", transform.position, .35f);
    }

    protected override void OnSelectExiting(SelectExitEventArgs args)
    {
        base.OnSelectExiting(args);
        hand = null;
        if (!uprooted)
        {
            transform.position = planted;
            return;
        }
        var body = gameObject.AddComponent<Rigidbody>();
        body.mass = .012f;
        body.maxDepenetrationVelocity = .35f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        if (plant != null) Physics.IgnoreCollision(grip, plant.GetComponent<CapsuleCollider>());
        Destroy(gameObject, 6f);
    }

    static Mesh WeedMesh()
    {
        if (weedLeaves != null) return weedLeaves;
        var vertices = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();
        for (int i = 0; i < 6; i++)
        {
            var turn = Quaternion.Euler(0f, i * 137.5f, 0f);
            float length = i % 2 == 0 ? .087f : .063f;
            int start = vertices.Count;
            foreach (var point in new[] {
                new Vector3(0,.004f,0), new Vector3(-.27f,.39f,.35f),
                new Vector3(-.31f,.53f,.70f), new Vector3(-.13f,.54f,.94f),
                new Vector3(0,.49f,1), new Vector3(.26f,.47f,.85f),
                new Vector3(.31f,.39f,.52f), new Vector3(.19f,.25f,.26f),
                new Vector3(0,.55f,.56f), new Vector3(0,.31f,.55f) })
                vertices.Add(turn * (point * length));
            for (int j = 0; j < 8; j++)
            {
                int next = (j + 1) % 8;
                triangles.Add(start + 8); triangles.Add(start + j); triangles.Add(start + next);
                triangles.Add(start + 9); triangles.Add(start + next); triangles.Add(start + j);
            }
        }
        weedLeaves = new Mesh { name = "Розетка сорняка" };
        weedLeaves.SetVertices(vertices);
        weedLeaves.SetTriangles(triangles, 0);
        weedLeaves.RecalculateNormals();
        return weedLeaves;
    }
}

