using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Open, physical harvest basket. Only its arched handle is an XR grab target.</summary>
public sealed class CarryBasket : XRGrabInteractable
{
    internal static CarryBasket Instance { get; private set; }
    const float Height = .155f;
    const float Wall = .012f;
    const float Floor = .014f;
    static readonly Vector2 BaseHalf = new Vector2(.187f, .119f);
    static readonly Vector2 RimHalf = new Vector2(.201f, .133f);

    struct Packed
    {
        public Fruit fruit;
        public Rigidbody body;
        public Bounds space;
        public LayerMask previousExclusions;
        public int previousPriority;
        public RigidbodyInterpolation previousInterpolation;
    }

    readonly List<Packed> packed = new List<Packed>();
    readonly Collider[] overlaps = new Collider[48];
    readonly List<MeshCollider> handHeldInside = new List<MeshCollider>(2);
    BoxCollider handZone;
    Collider[] basketParts;
    float nextPour;

    protected override void Awake()
    {
        Instance = this;
        var body = GetComponent<Rigidbody>();
        body.mass = .85f;
        body.maxDepenetrationVelocity = .45f;
        limitLinearVelocity = true;
        maxLinearVelocityDelta = 2f;
        limitAngularVelocity = true;
        maxAngularVelocityDelta = 8f;
        throwOnDetach = false;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.solverIterations = 12;
        body.solverVelocityIterations = 4;

        Box(transform, new Vector3(0, Floor * .5f, 0), new Vector3(BaseHalf.x*2, Floor, BaseHalf.y*2));
        for (int side = -1; side <= 1; side += 2)
        {
            AddWall(side, true);
            AddWall(side, false);
        }
        handZone = Box(transform, Vector3.up * .155f,
            new Vector3(2f * RimHalf.x + .04f, .33f, 2f * RimHalf.y + .04f));
        handZone.isTrigger = true;

        colliders.Clear();
        for (int i = 0; i < 10; i++)
        {
            Vector3 start = HandlePoint(i);
            Vector3 end = HandlePoint(i + 1);
            var part = new GameObject("Дуга ручки").transform;
            part.SetParent(transform, false);
            part.localPosition = (start + end) * .5f;
            part.localRotation = Quaternion.FromToRotation(Vector3.up, end - start);
            var grip = part.gameObject.AddComponent<CapsuleCollider>();
            grip.radius = .011f;
            grip.height = (end - start).magnitude + 2f * grip.radius;
            grip.contactOffset = .001f;
            colliders.Add(grip);
        }
        useDynamicAttach = true;
        movementType = MovementType.VelocityTracking;
        retainTransformParent = false;
        basketParts = GetComponentsInChildren<Collider>();
        base.Awake();
    }

    static Vector3 HandlePoint(int i)
    {
        float angle = Mathf.PI * i / 10f;
        return new Vector3(0f, .145f + .145f * Mathf.Sin(angle), .132f * Mathf.Cos(angle));
    }

    static BoxCollider Box(Transform owner, Vector3 center, Vector3 size)
    {
        var box = owner.gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.contactOffset = .001f;
        return box;
    }

    void AddWall(int sign, bool end)
    {
        var side = new GameObject("Борт").transform;
        side.SetParent(transform, false);
        float bottom = end ? BaseHalf.x : BaseHalf.y;
        float top = end ? RimHalf.x : RimHalf.y;
        float centre = sign * ((top + bottom) * .5f - Wall * .5f);
        float angle = Mathf.Atan2(top - bottom, Height) * Mathf.Rad2Deg * sign;
        side.localPosition = end ? new Vector3(centre, Height * .5f, 0) : new Vector3(0, Height * .5f, centre);
        side.localRotation = end ? Quaternion.Euler(0, 0, -angle) : Quaternion.Euler(angle, 0, 0);
        float length = Mathf.Sqrt(Height * Height + (top-bottom) * (top-bottom));
        Box(side, Vector3.zero, end ? new Vector3(Wall, length, RimHalf.y*2) : new Vector3(RimHalf.x*2, length, Wall));
    }

    public bool Contains(Fruit fruit)
    {
        if (fruit.Hull == null || fruit.Used) return false;
        if (fruit.StoredIn == this) return true;
        var hull = fruit.Hull;
        Vector3 center = transform.InverseTransformPoint(hull.transform.TransformPoint(hull.sharedMesh.bounds.center));
        if (center.y < Floor || center.y > Height + .025f) return false;
        Vector2 half = Vector2.Lerp(BaseHalf, RimHalf, center.y / Height);
        return Mathf.Abs(center.x) < half.x - Wall && Mathf.Abs(center.z) < half.y - Wall;
    }

    static Vector3 HalfSize(MeshCollider hull)
    {
        var size = Vector3.Scale(hull.sharedMesh.bounds.size, hull.transform.lossyScale);
        return new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * .5f;
    }

    // Keep the mesh solid for the hands' proximity casts. Packed bodies do not resolve
    // physical contacts with the moving basket, one another or objects outside its walls.
    internal bool TryStow(Fruit fruit)
    {
        if (fruit.StoredIn == this) return true;
        if (fruit.Used || transform.up.y < .75f) return false;
        var hull = fruit.Hull;
        var half = HalfSize(hull);
        var center = hull.transform.TransformPoint(hull.sharedMesh.bounds.center);
        if (!FindSpace(fruit, transform.InverseTransformPoint(center), half, out var local)) return false;

        var body = fruit.GetComponent<Rigidbody>();
        packed.Add(new Packed {
            fruit = fruit, body = body, space = new Bounds(local, half * 2f),
            previousExclusions = hull.excludeLayers, previousPriority = hull.layerOverridePriority,
            previousInterpolation = body.interpolation
        });
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        hull.layerOverridePriority = 101;
        hull.excludeLayers = ~0;
        SetHandClearance(hull, false);
        fruit.StoredIn = this;

        var root = fruit.transform;
        root.SetParent(transform, true);
        Quaternion hullInRoot = Quaternion.Inverse(root.rotation) * hull.transform.rotation;
        root.rotation = transform.rotation * Quaternion.Inverse(hullInRoot);
        root.position += transform.TransformPoint(local) - hull.transform.TransformPoint(hull.sharedMesh.bounds.center);
        GameSaver.RequestSave();
        return true;
    }

    bool FindSpace(Fruit fruit, Vector3 preferred, Vector3 half, out Vector3 local)
    {
        local = default;
        const float gap = .002f;
        float y = Floor + half.y + gap;
        if (y > Height) return false;
        Vector2 inside = Vector2.Lerp(BaseHalf, RimHalf, y / Height) - Vector2.one * Wall;
        Vector2 step = new Vector2(2f * half.x + gap, 2f * half.z + gap);
        int nx = Mathf.Min(12, Mathf.FloorToInt(2f * inside.x / step.x));
        int nz = Mathf.Min(10, Mathf.FloorToInt(2f * inside.y / step.y));
        float best = float.PositiveInfinity;
        for (int z = 0; z < nz; z++)
        for (int x = 0; x < nx; x++)
        {
            var candidate = new Vector3((x - (nx-1)*.5f)*step.x, y, (z - (nz-1)*.5f)*step.y);
            float distance = (candidate-preferred).sqrMagnitude;
            if (distance >= best) continue;
            var space = new Bounds(candidate, 2f * half + Vector3.one * gap);
            bool occupied = false;
            foreach (var item in packed)
                if (space.Intersects(item.space)) { occupied = true; break; }
            if (occupied || Obstructed(fruit, transform.TransformPoint(candidate), half)) continue;
            best = distance;
            local = candidate;
        }
        return best < float.PositiveInfinity;
    }

    bool Obstructed(Fruit fruit, Vector3 center, Vector3 half)
    {
        int count = Physics.OverlapBoxNonAlloc(center, half, overlaps, transform.rotation,
            ~0, QueryTriggerInteraction.Ignore);
        if (count == overlaps.Length) return true;
        for (int i = 0; i < count; i++)
        {
            var hit = overlaps[i];
            if (hit == fruit.Hull || hit.transform.IsChildOf(transform) || hit.GetComponent<Plant>() != null) continue;
            return true;
        }
        return false;
    }

    internal void Unpack(Fruit fruit)
    {
        for (int i = 0; i < packed.Count; i++)
            if (packed[i].fruit == fruit)
            {
                ReleaseAt(i);
                SetHandClearance(fruit.Hull, true);
                return;
            }
    }

    void ReleaseAt(int i)
    {
        var item = packed[i];
        packed.RemoveAt(i);
        if (item.fruit == null) return;
        var hull = item.fruit.Hull;
        item.fruit.StoredIn = null;
        item.fruit.transform.SetParent(null, true);
        hull.excludeLayers = item.previousExclusions;
        hull.layerOverridePriority = item.previousPriority;
        item.body.position = item.fruit.transform.position;
        item.body.rotation = item.fruit.transform.rotation;
        item.body.interpolation = item.previousInterpolation;
        item.body.isKinematic = false;
        item.body.useGravity = true;
        item.body.linearVelocity = Vector3.zero;
        item.body.angularVelocity = Vector3.zero;
        item.body.WakeUp();
        GameSaver.RequestSave();
    }

    void FixedUpdate()
    {
        // A far grab can move a fruit outside the sensor before a trigger pair is created.
        for (int i = handHeldInside.Count - 1; i >= 0; i--)
        {
            var hull = handHeldInside[i];
            if (hull == null) { handHeldInside.RemoveAt(i); continue; }
            if (!handZone.bounds.Intersects(hull.bounds) || !hull.GetComponentInParent<XRGrabInteractable>().isSelected)
                SetHandClearance(hull, false);
        }
        if (packed.Count == 0 || transform.up.y > .50f || Time.fixedTime < nextPour) return;
        int lowest = -1;
        float height = float.PositiveInfinity;
        for (int i = 0; i < packed.Count; i++)
        {
            var item = packed[i];
            if (item.fruit == null) { packed.RemoveAt(i--); continue; }
            Vector3 center = transform.TransformPoint(item.space.center);
            if (center.y >= height || Obstructed(item.fruit, center, item.space.extents)) continue;
            lowest = i;
            height = center.y;
        }
        if (lowest < 0) return;
        ReleaseAt(lowest);
        nextPour = Time.fixedTime + .18f;
    }

    public CarryFruitSave SaveFruit(Fruit fruit)
    {
        var hull = fruit.Hull;
        return new CarryFruitSave {
            crop = fruit.CropName, price = fruit.Price,
            position = transform.InverseTransformPoint(hull.transform.TransformPoint(hull.sharedMesh.bounds.center)),
            rotation = Quaternion.Inverse(transform.rotation) * hull.transform.rotation,
            size = Vector3.Scale(hull.sharedMesh.bounds.size, hull.transform.lossyScale)
        };
    }

    public void RestoreFruit(CropInfo crop, CarryFruitSave item)
    {
        // Older slots stored the dimensions of a sphere or a short cone for carrots.
        bool oldCarrot = crop.Name == "Морковь" && item.size.y < 2f * Mathf.Max(item.size.x, item.size.z);
        // The detailed radish always has a fixed physical size, including saves made with the old sphere.
        bool useModelSize = oldCarrot || crop.Name == "Редис" || crop.Name == "Малина";
        var fruit = Fruit.Spawn(crop, item.price, transform.TransformPoint(item.position),
            transform.rotation, useModelSize ? Fruit.SizeFor(crop) : item.size);
        if (TryStow(fruit)) return;
        // Older saves could contain a heap larger than the open carrying space.
        var storage = FruitBasket.Find();
        if (storage != null)
        {
            fruit.gameObject.SetActive(false);
            Destroy(fruit.gameObject);
            storage.Store(crop, item.price);
        }
    }

    void SetHandClearance(MeshCollider hull, bool held)
    {
        if (held)
        {
            if (handHeldInside.Contains(hull)) return;
            handHeldInside.Add(hull);
        }
        else if (!handHeldInside.Remove(hull)) return;
        foreach (var part in basketParts)
            if (!part.isTrigger) Physics.IgnoreCollision(hull, part, held);
    }

    void OnTriggerStay(Collider other)
    {
        var fruit = other.GetComponentInParent<Fruit>();
        if (fruit == null || fruit.StoredIn != null || fruit.Used) return;
        var grab = fruit.GetComponent<XRGrabInteractable>();
        SetHandClearance(fruit.Hull, grab.isSelected);
        if (!grab.isSelected && transform.up.y >= .75f && Contains(fruit)) TryStow(fruit);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Fruit>() != null) GameSaver.RequestSave();
    }

    void OnTriggerExit(Collider other)
    {
        var fruit = other.GetComponentInParent<Fruit>();
        if (fruit == null) return;
        SetHandClearance(fruit.Hull, false);
        GameSaver.RequestSave();
    }

    protected override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }
}

