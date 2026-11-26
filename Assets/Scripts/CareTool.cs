using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class CareTool : MonoBehaviour
{
    public CareAction Action = CareAction.Feed;
    [Tooltip("Сколько применений осталось. -1 — без ограничения")]
    public int Uses = -1;
    [Tooltip("Большой запасной мешок для ручного наполнения пакета")]
    public bool RefillSack;
    public bool HasUses => Uses != 0;
    public static CareTool FertilizerPacket { get; private set; }
    public float FertilizerAmount { get; private set; }
    public float PartialFeedDose => dose;

    XRGrabInteractable grab;
    Transform moving, contents;
    ParticleSystem particles;
    ParticleSystem.Particle[] refillParticles;
    Material grainMaterial;
    bool open;
    float pose, pulse, dose, grainCount;
    int capacity;
    FertilizerFill fill;
    AudioSource grainSound;
    Vector3 lastMouth, inheritedVelocity;
    readonly System.Collections.Generic.List<FallingDose> fallingDoses = new System.Collections.Generic.List<FallingDose>(8);
    struct FallingDose { public Vector3 position, velocity; public float age, amount; }
    readonly RaycastHit[] hits = new RaycastHit[32];
    readonly Collider[] nozzleContacts = new Collider[16];
    Transform fixedJaw;
    Collider shears;
    PruningTarget cutting;
    bool closing;

    void Awake()
    {
        capacity = Mathf.Max(1, Uses);
        FertilizerAmount = Mathf.Max(0, Uses);
    }

    void OnEnable()
    {
        if (Action == CareAction.Feed && !RefillSack) FertilizerPacket = this;
    }

    void OnDisable()
    {
        if (FertilizerPacket == this) FertilizerPacket = null;
        GreenhouseAudio.Silence(grainSound);
        fallingDoses.Clear();
    }

    public void RestoreFertilizer(float amount, float partialDose)
    {
        if (Uses < 0 || RefillSack) return;
        SetFertilizerAmount(amount);
        dose = Mathf.Clamp(partialDose, 0f, .99999f);
    }

    void SetFertilizerAmount(float amount)
    {
        FertilizerAmount = Mathf.Clamp(amount, 0f, capacity);
        Uses = Mathf.CeilToInt(FertilizerAmount);
    }

    void Start()
    {
        grab = GetComponent<XRGrabInteractable>();
        moving = transform.Find(Action == CareAction.Feed ? "Fold" :
            Action == CareAction.Spray ? "PumpTrigger" : "MovingJaw");
        contents = transform.Find("Granules");
        if (Action == CareAction.Prune)
        {
            fixedJaw = transform.Find("FixedJaw");
            shears = GetComponent<Collider>();
        }
        if (Action == CareAction.Feed && contents != null)
        {
            grainSound = GreenhouseAudio.Loop(transform, "Grains", Vector3.up * .077f);
            fill = new FertilizerFill(contents);
            lastMouth = transform.TransformPoint(Vector3.up * .077f);
        }
        grab.activated.AddListener(Activate);
        if (Action != CareAction.Prune) BuildParticles();
    }

    void BuildParticles()
    {
        var emitter = new GameObject(Action == CareAction.Feed ? "Falling granules" : "Spray mist");
        emitter.transform.SetParent(transform, false);
        particles = emitter.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Action == CareAction.Feed ? 300 : 140;
        main.gravityModifier = RefillSack ? 0f : Action == CareAction.Feed ? 1f : 0.22f;
        if (RefillSack) refillParticles = new ParticleSystem.Particle[main.maxParticles];
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        if (Action == CareAction.Feed)
        {
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            grainMaterial = CropModel.CreateMaterial("Гранулы", new Color(0.66f, 0.45f, 0.22f), 0.13f, 0);
            renderer.sharedMaterial = grainMaterial;
            var collision = particles.collision;
            collision.enabled = !RefillSack;
            collision.type = ParticleSystemCollisionType.World;
            collision.enableDynamicColliders = false;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.bounce = 0.12f;
            collision.dampen = 0.75f;
        }
        else renderer.sharedMaterial = Resources.Load<Material>("WaterEffects/SprayMist");
        particles.Play();
    }

    void Activate(ActivateEventArgs args)
    {
        if (!grab.isSelected) return;
        if (Action == CareAction.Feed)
        {
            open = !open;
            GreenhouseAudio.Play("Paper", transform.position, .46f);
            return;
        }
        if (!HasUses) return;
        if (Action == CareAction.Prune)
        {
            if (closing || pose > 0f || fixedJaw == null || moving == null) return;
            cutting = PruningTarget.BetweenBlades(fixedJaw);
            closing = true;
        }
        else
        {
            if (pulse > 0.06f) return;
            pulse = 0.25f;
            var nozzle = transform.TransformPoint(new Vector3(-0.062f, 0.091f, 0));
            GreenhouseAudio.Play("Mist", nozzle, .48f);
            var direction = -transform.right;
            for (int i = 0; i < 24; i++) Emit(nozzle, direction, false);
            if (ApplyAlong(nozzle, direction, 0.53f)) Consume();
        }
    }

    void Update()
    {
        if (grab == null) return;
        pulse = Mathf.Max(0, pulse - Time.deltaTime);
        if (Action == CareAction.Prune)
        {
            if (!grab.isSelected) { closing = false; cutting = null; }
            pose = Mathf.MoveTowards(pose, closing ? 1f : 0f, Time.deltaTime * (closing ? 11f : 8f));
            if (moving != null) moving.localRotation = Quaternion.AngleAxis(-22f * pose, Vector3.forward);
            if (closing && cutting == null) cutting = PruningTarget.BetweenBlades(fixedJaw);
            if (closing && pose >= 1f)
            {
                GreenhouseAudio.Play("Snip", fixedJaw.position, .62f);
                if (cutting != null && cutting.Cut(fixedJaw, shears)) Consume();
                cutting = null;
                closing = false;
            }
            return;
        }
        float target = Action == CareAction.Feed ? (open ? 1f : 0f) : (pulse > 0.11f ? 1f : 0f);
        pose = Mathf.MoveTowards(pose, target, Time.deltaTime * (Action == CareAction.Feed ? 4f : 12f));
        if (moving != null)
            moving.localRotation = Action == CareAction.Feed ? Quaternion.Euler(128f * pose, 0, 0) :
                Quaternion.Euler(0, 0, 29f * pose);
        if (Action != CareAction.Feed) return;
        if (fill == null) return;
        float rate = PourFertilizer();
        GreenhouseAudio.SetLevel(grainSound, .48f * Mathf.Clamp01(rate));
    }

    float PourFertilizer()
    {
        UpdateFallingDoses();
        if (RefillSack) DrawRefillGrains();
        Vector3 gravity = Physics.gravity;
        if (gravity.sqrMagnitude < .0001f) return 0f;
        Vector3 mouth = transform.TransformPoint(Vector3.up * .077f);
        if (Time.deltaTime > 0f)
            inheritedVelocity = Vector3.Lerp(inheritedVelocity,
                Vector3.ClampMagnitude((mouth-lastMouth)/Time.deltaTime, 2.5f), 1f-Mathf.Exp(-18f*Time.deltaTime));
        lastMouth = mouth;
        float fraction = RefillSack || Uses < 0 ? 1f : FertilizerAmount / capacity;
        contents.gameObject.SetActive(HasUses);
        if (!HasUses) return 0f;
        Vector3 down = gravity.normalized;
        fill.Refresh(transform.InverseTransformDirection(-down), fraction);
        bool inverted = Vector3.Dot(transform.up, down) > .98f;
        if (!open || pose < .85f || (!inverted && fill.Head <= .00015f)) return 0f;
        if (RefillSack && !grab.isSelected) return 0f;
        float rate = Mathf.Clamp(Mathf.Sqrt(fill.Head/.035f), .10f, 1.6f);
        Vector3 outward = transform.TransformDirection(new Vector3(fill.Spout.x,0,fill.Spout.z).normalized);
        Vector3 lip = transform.TransformPoint(fill.Spout) + outward*.003f + transform.up*.004f;
        Vector3 launch = inheritedVelocity + (outward*.55f + transform.up*.45f)
            * Mathf.Min(.55f, Mathf.Sqrt(2f*gravity.magnitude*fill.Head));
        float amount = Time.deltaTime * rate * (RefillSack ? 3f : 1f / .75f);
        if (!RefillSack && Uses >= 0)
        {
            amount = Mathf.Min(amount, FertilizerAmount);
            SetFertilizerAmount(FertilizerAmount - amount);
            GameSaver.RequestSave();
        }
        if (RefillSack)
        {
            const float perGrain = .04f;
            grainCount += amount;
            while (grainCount >= perGrain)
            {
                fallingDoses.Add(new FallingDose { position = lip, velocity = launch + Random.insideUnitSphere * .045f, amount = perGrain });
                grainCount -= perGrain;
            }
            return rate;
        }
        grainCount += amount*72f;
        while (grainCount >= 1f)
        {
            Emit(lip, launch, true);
            grainCount--;
        }
        dose += amount;
        while (dose >= .99999f)
        {
            dose = Mathf.Max(0f, dose-1f);
            fallingDoses.Add(new FallingDose { position = lip, velocity = launch });
        }
        return rate;
    }

    // The reserve sack renders the very same grains that cross the packet opening.
    void DrawRefillGrains()
    {
        int count = Mathf.Min(fallingDoses.Count, refillParticles.Length);
        for (int i = 0; i < count; i++)
        {
            refillParticles[i].position = fallingDoses[i].position;
            refillParticles[i].startColor = Color.white;
            refillParticles[i].startSize = .0048f;
            refillParticles[i].startLifetime = 1f;
            refillParticles[i].remainingLifetime = 1f;
        }
        particles.SetParticles(refillParticles, count);
    }

    void UpdateFallingDoses()
    {
        for (int i=fallingDoses.Count-1; i>=0; i--)
        {
            var d = fallingDoses[i];
            float dt = Time.deltaTime;
            Vector3 step = d.velocity*dt + Physics.gravity*(.5f*dt*dt);
            var packet = RefillSack ? FertilizerPacket : null;
            bool accepting = packet != null && packet.open && packet.pose >= .85f && packet.Uses >= 0;
            float mouthT = 0f;
            bool aimed = accepting && FertilizerFill.AimedIntoMouth(packet.transform.InverseTransformPoint(d.position),
                packet.transform.InverseTransformPoint(d.position + step), out mouthT);
            int n = Physics.RaycastNonAlloc(d.position, step.normalized, hits, step.magnitude, ~0, QueryTriggerInteraction.Ignore);
            int first = -1;
            for (int j=0; j<n; j++)
                if (!hits[j].collider.transform.IsChildOf(transform) &&
                    !(aimed && hits[j].collider.transform.IsChildOf(packet.transform)) &&
                    (first < 0 || hits[j].distance < hits[first].distance))
                    first = j;
            if (aimed && mouthT <= 1f && (first < 0 || hits[first].distance >= mouthT * step.magnitude))
            {
                if (packet.FertilizerAmount < packet.capacity)
                {
                    packet.SetFertilizerAmount(packet.FertilizerAmount + d.amount);
                    GameSaver.RequestSave();
                }
                fallingDoses.RemoveAt(i);
                continue;
            }
            if (first >= 0 && !RefillSack)
            {
                var hit = hits[first];
                var plant = hit.collider.GetComponentInParent<Plant>();
                if (plant != null) plant.ApplyCare(Action);
                else hit.collider.GetComponentInParent<PlantBed>()?.TryCareAt(Action, hit.point);
            }
            d.age += dt;
            if (first >= 0 || d.age > 2f) { fallingDoses.RemoveAt(i); continue; }
            d.position += step;
            d.velocity += Physics.gravity*dt;
            fallingDoses[i] = d;
        }
    }

    void Emit(Vector3 position, Vector3 direction, bool grain)
    {
        float variation = grain ? 0.06f : 0.23f;
        var e = new ParticleSystem.EmitParams {
            position = position + Random.insideUnitSphere * (grain ? 0.004f : 0.001f),
            velocity = (grain ? direction : direction * Random.Range(1.45f, 1.85f)) + Random.insideUnitSphere * variation,
            startLifetime = grain ? Random.Range(1.35f, 1.9f) : 0.31f,
            startSize = grain ? Random.Range(0.0028f, 0.0046f) : Random.Range(0.004f, 0.012f),
            startColor = grain ? Color.white : new Color(0.76f, 0.91f, 0.95f, 0.5f)
        };
        particles.Emit(e, 1);
    }

    bool ApplyAlong(Vector3 origin, Vector3 direction, float range)
    {
        // A nozzle can now enter the foliage. A ray starting inside the crop capsule misses it.
        int touching = Physics.OverlapSphereNonAlloc(origin, .002f, nozzleContacts, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < touching; i++)
        {
            var target = nozzleContacts[i].GetComponent<Plant>();
            if (target != null) return target.ApplyCare(Action);
        }
        int n = Physics.RaycastNonAlloc(origin, direction, hits, range, ~0, QueryTriggerInteraction.Collide);
        float nearest = range + 0.001f;
        Plant plant = null;
        PlantBed bed = null;
        Vector3 point = origin;
        for (int i = 0; i < n; i++)
        {
            var hit = hits[i];
            if (hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
            var candidate = hit.collider.GetComponentInParent<Plant>();
            var soil = hit.collider.GetComponentInParent<PlantBed>();
            if (candidate == null && soil == null && hit.collider.isTrigger) continue;
            nearest = hit.distance;
            plant = candidate;
            bed = soil;
            point = hit.point;
        }
        return plant != null ? plant.ApplyCare(Action) : bed != null && bed.TryCareAt(Action, point);
    }

    public void Consume() { if (Uses > 0) Uses--; }

    void OnDestroy()
    {
        if (grab != null) grab.activated.RemoveListener(Activate);
        fill?.Dispose();
        if (grainMaterial != null) Destroy(grainMaterial);
    }
}

