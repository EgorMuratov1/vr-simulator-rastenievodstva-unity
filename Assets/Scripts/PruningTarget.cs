using System.Collections.Generic;
using UnityEngine;

/// <summary>The base of one detachable branch, leaf stalk or side shoot.</summary>
public sealed class PruningTarget : MonoBehaviour
{
    public const int PartCount = 3;
    public const int AllParts = (1 << PartCount) - 1;
    static readonly List<PruningTarget> attached = new List<PruningTarget>();

    Plant owner;
    int part;
    float length;

    public static int Remaining(int mask)
    {
        int count = 0;
        for (int i = 0; i < PartCount; i++)
            if ((mask & (1 << i)) == 0) count++;
        return count;
    }

    public void Bind(Plant plant, int index, float stalkLength)
    {
        owner = plant;
        part = index;
        length = stalkLength;
        if (isActiveAndEnabled) attached.Add(this);
    }

    void OnEnable()
    {
        if (owner != null) attached.Add(this);
    }

    void OnDisable() => attached.Remove(this);

    // A short capsule around the cutting edges accepts approaches from either face of the jaws.
    internal static float EdgeDistanceSquared(Vector3 p)
    {
        Vector3 closest = new Vector3(.009f, Mathf.Clamp(p.y, .032f, .062f), .001f);
        return (p - closest).sqrMagnitude;
    }

    public static PruningTarget BetweenBlades(Transform hinge)
    {
        PruningTarget best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var target in attached)
        {
            var p = hinge.InverseTransformPoint(target.transform.position);
            float distance = EdgeDistanceSquared(p);
            if (distance > .018f * .018f) continue;
            if (distance >= bestDistance) continue;
            best = target;
            bestDistance = distance;
        }
        return best;
    }

    public bool Cut(Transform hinge, Collider shears)
    {
        if (owner == null || EdgeDistanceSquared(hinge.InverseTransformPoint(transform.position)) > .029f * .029f ||
            !owner.RecordCut(part)) return false;

        // Reuse the visible piece at its actual pose, including the scale of the plant.
        enabled = false;
        transform.SetParent(null, true);
        var hull = gameObject.AddComponent<CapsuleCollider>();
        hull.center = Vector3.up * (length * .5f);
        hull.radius = .025f;
        hull.height = length;
        var body = gameObject.AddComponent<Rigidbody>();
        body.mass = .015f;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Physics.IgnoreCollision(hull, owner.GetComponent<CapsuleCollider>());
        Physics.IgnoreCollision(hull, shears);
        owner = null;
        Destroy(gameObject, 12f);
        return true;
    }
}
