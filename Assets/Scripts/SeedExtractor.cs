using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class SeedExtractor : MonoBehaviour
{
    public Transform Outlet;
    public IEnumerable<KeyValuePair<string, int>> Stock => _stock;
    public float TurnDegrees { get; private set; }

    readonly Dictionary<string, int> _stock = new Dictionary<string, int>();
    readonly List<GameObject> _samples = new List<GameObject>();
    Transform _rotor, _paddles, _grip, _hand;
    Vector3 _handOffset;
    Transform _handVisual;
    Vector3 _visualRestPosition, _visualContact;
    float _lastAngle, _wheelDegrees;
    bool _tracking;
    AudioSource crankSound, grindSound;
    float crankSpeed;
    TextMesh _counter;

    public const int TurnsPerBatch = 3;
    const float BatchDegrees = 360f * TurnsPerBatch;
    const int FruitsPerPacket = 3;
    public float Crushed { get; private set; }
    readonly Queue<string> _outputs = new Queue<string>();
    public IEnumerable<string> OutputQueue => _outputs;
    int PacketsWaiting => _outputs.Count;
    readonly List<Fruit> _hopper = new List<Fruit>();
    readonly List<Vector3> _feedStarts = new List<Vector3>();
    readonly List<Quaternion> _feedRotations = new List<Quaternion>();
    float _startArc;
    int _fruitCount;
    Transform _pulp, _packetStart;
    Material _pulpMaterial;
    Mesh _pulpMesh;
    Vector3[] _rest, _deformed;
    Rigidbody _sliding;
    XRGrabInteractable _packetGrab;
    Vector3 _slideEnd;
    float _slideTime;

    void Awake()
    {
        var model = transform.Find("DrumMachine");
        _rotor = model.Find("Rotor");
        _paddles = model.Find("HopperPaddles");
        PoseDrive();
        crankSound = GreenhouseAudio.Loop(_rotor, "Crank");
        grindSound = GreenhouseAudio.Loop(_paddles, "Grind");
        _grip = _rotor.Find("Handgrip");
        var hit = _grip.gameObject.AddComponent<CapsuleCollider>();
        hit.direction = 0;
        hit.radius = 0.022f;
        hit.height = 0.072f;
        var grab = _grip.gameObject.AddComponent<XRSimpleInteractable>();
        grab.selectFilters.Add(new XRSelectFilterDelegate((interactor, _) =>
            interactor is XRBaseInputInteractor && (_hand != null
                ? _hand == interactor.transform
                : Vector3.Distance(_grip.position, interactor.transform.position) <= 0.115f)));
        grab.selectEntered.AddListener(StartTurning);
        grab.selectExited.AddListener(StopTurning);

        AddHopperSurface("Floor", new Vector3(0, 0.316f, 0), new Vector3(0.2136f, 0.003f, 0.2136f), Quaternion.identity);
        for (int i = 0; i < 4; i++)
        {
            var side = Quaternion.Euler(0f, i * 90f, 0f);
            AddHopperSurface("Wall", side * new Vector3(0, 0.3415f, 0.1152f),
                new Vector3(0.2496f, 0.052f, 0.0056f), side * Quaternion.Euler(19.93f, 0, 0));
        }
        _packetStart = new GameObject("Discharge throat").transform;
        _packetStart.SetParent(transform, false);
        _packetStart.localPosition = new Vector3(0f, 0.060f, 0.038f);
        var pulp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pulp.GetComponent<Collider>().enabled = false;
        Destroy(pulp.GetComponent<Collider>());
        _pulp = pulp.transform;
        _pulp.name = "Fruit pulp";
        _pulp.SetParent(transform, false);
        _pulpMesh = pulp.GetComponent<MeshFilter>().mesh;
        _pulpMesh.MarkDynamic();
        _rest = _pulpMesh.vertices;
        _deformed = new Vector3[_rest.Length];
        _pulpMaterial = new Material(CropModel.FruitMaterial("Помидор"));
        _pulpMaterial.SetFloat("_Glossiness", 0.38f);
        pulp.GetComponent<Renderer>().sharedMaterial = _pulpMaterial;

        var label = new GameObject("Загрузка");
        label.transform.SetParent(transform, false);
        label.transform.localPosition = Vector3.up * 0.68f;
        _counter = label.AddComponent<TextMesh>();
        _counter.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.GetComponent<MeshRenderer>().sharedMaterial = _counter.font.material;
        _counter.fontSize = 64;
        _counter.characterSize = 0.003f;
        _counter.anchor = TextAnchor.MiddleCenter;
        _counter.alignment = TextAlignment.Center;
        RefreshSamples();
        RefreshCounter();
    }

    void StartTurning(SelectEnterEventArgs args)
    {
        _startArc = 0f;
        _hand = args.interactorObject.transform;
        _handOffset = _rotor.parent.InverseTransformVector(_grip.position - _hand.position);
        foreach (var visual in FindObjectsByType<ControllerHandVisual>(FindObjectsInactive.Exclude))
        {
            if (visual.transform.parent == null || !_hand.IsChildOf(visual.transform.parent)) continue;
            _handVisual = visual.transform;
            _visualRestPosition = _handVisual.localPosition;
            _visualContact = _handVisual.InverseTransformPoint(_grip.position);
            break;
        }
        _tracking = false;
        ReadHandle();
    }

    void StopTurning(SelectExitEventArgs args)
    {
        if (_hand == args.interactorObject.transform)
        {
            ReleaseHand();
            GameSaver.RequestSave();
        }
    }

    void OnDisable()
    {
        ReleaseHand();
        GreenhouseAudio.Silence(crankSound);
        GreenhouseAudio.Silence(grindSound);
    }

    void ReleaseHand()
    {
        if (_handVisual != null) _handVisual.localPosition = _visualRestPosition;
        _handVisual = null;
        _hand = null;
        _tracking = false;
    }

    void LateUpdate()
    {
        bool removed = false;
        for (int i = _hopper.Count - 1; i >= 0; i--)
        {
            if (IsAvailable(_hopper[i])) continue;
            _hopper.RemoveAt(i);
            removed = true;
        }
        if (removed)
        {
            RefreshCounter();
            GameSaver.RequestSave();
        }
        crankSpeed = 0f;
        if (_hand != null)
        {
            ReadHandle();
            if (_handVisual != null)
                _handVisual.position = _grip.position - _handVisual.TransformVector(_visualContact);
        }
        float motion = Mathf.InverseLerp(6f, 180f, crankSpeed);
        crankSound.pitch = .76f + .44f * motion;
        grindSound.pitch = .82f + .32f * motion;
        GreenhouseAudio.SetLevel(crankSound, .40f * motion);
        GreenhouseAudio.SetLevel(grindSound, _fruitCount > 0 ? .54f * motion : 0f);
        if (_sliding != null) AdvancePacket();
        else if (PacketsWaiting > 0) TryDispense();
        var cam = Camera.main;
        if (cam != null) _counter.transform.rotation = Quaternion.LookRotation(_counter.transform.position - cam.transform.position);
    }

    // Project onto the wheel plane. Axial drift and a larger hand circle do not break the grip.
    static float ReadTurnDelta(Vector3 p, ref float lastAngle, ref bool tracking)
    {
        const float centerDeadZone = 0.025f;
        if (p.y * p.y + p.z * p.z < centerDeadZone * centerDeadZone)
        {
            tracking = false;
            return 0f;
        }
        float angle = Mathf.Atan2(p.z, p.y) * Mathf.Rad2Deg;
        float delta = tracking ? Mathf.DeltaAngle(lastAngle, angle) : 0f;
        lastAngle = angle;
        tracking = true;
        return Mathf.Abs(delta) > 90f ? 0f : delta;
    }

    void ReadHandle()
    {
        var p = _rotor.parent.InverseTransformPoint(_hand.position) + _handOffset - _rotor.localPosition;
        float delta = ReadTurnDelta(p, ref _lastAngle, ref _tracking);
        if (Mathf.Abs(delta) < 0.00001f) return;
        crankSpeed = Mathf.Abs(delta) / Mathf.Max(.00001f, Time.deltaTime);
        _wheelDegrees = Mathf.Repeat(_wheelDegrees + delta, 360f);
        PoseDrive();
        if (PacketsWaiting > 0 || _sliding != null) return;
        if (_fruitCount == 0)
        {
            if (_hopper.Count < FruitsPerPacket) { _startArc = 0f; return; }
            _startArc += delta;
            if (Mathf.Abs(_startArc) < 3f) return;
            BeginBatch();
            delta = _startArc;
            _startArc = 0f;
        }
        int oldPercent = Percent();
        TurnDegrees = Mathf.Clamp(TurnDegrees + delta, -BatchDegrees, BatchDegrees);
        Crushed = Mathf.Max(Crushed, Mathf.Abs(TurnDegrees) / BatchDegrees);
        PoseContents();
        if (Mathf.Abs(TurnDegrees) >= BatchDegrees) FinishBatch();
        if (oldPercent != Percent()) RefreshCounter();
    }

    void PoseDrive()
    {
        _rotor.localRotation = Quaternion.AngleAxis(_wheelDegrees, Vector3.right);
        _paddles.localRotation = Quaternion.AngleAxis(_wheelDegrees, Vector3.up);
    }

    int Percent() => Mathf.FloorToInt(Mathf.Abs(TurnDegrees) * 100f / BatchDegrees);

    void AddHopperSurface(string part, Vector3 center, Vector3 size, Quaternion rotation)
    {
        var wall = new GameObject("Hopper " + part);
        wall.transform.SetParent(transform, false);
        wall.transform.localPosition = center;
        wall.transform.localRotation = rotation;
        var surface = wall.AddComponent<BoxCollider>();
        surface.size = size;
        surface.contactOffset = 0.001f;
    }

    bool IsAvailable(Fruit fruit)
    {
        if (fruit == null || fruit.Used || !fruit.gameObject.activeInHierarchy) return false;
        if (CarryBasket.Instance != null && CarryBasket.Instance.Contains(fruit)) return false;
        var grab = fruit.GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected) return false;
        Vector3 p = transform.InverseTransformPoint(fruit.Hull.bounds.center);
        return Mathf.Abs(p.x) < 0.1206f && Mathf.Abs(p.z) < 0.1206f && p.y >= 0.3105f && p.y < 0.5745f;
    }

    public bool IsInHopper(Fruit fruit) => _hopper.Contains(fruit) && IsAvailable(fruit);

    void OnTriggerStay(Collider other)
    {
        var fruit = other.GetComponentInParent<Fruit>();
        if (fruit == null || _hopper.Contains(fruit) || !IsAvailable(fruit)) return;
        _hopper.Add(fruit);
        RefreshCounter();
        GameSaver.RequestSave();
    }

    void BeginBatch()
    {
        int count = _hopper.Count / FruitsPerPacket * FruitsPerPacket;
        Color mixture = Color.clear;
        for (int i = 0; i < count; i++)
        {
            Fruit fruit = _hopper[i];
            fruit.Used = true;
            _stock.TryGetValue(fruit.CropName, out int previous);
            _stock[fruit.CropName] = previous + 1;
            mixture += CropPalette.Fruit(fruit.CropName);
            var pivot = new GameObject(fruit.CropName);
            pivot.transform.SetParent(transform, false);
            pivot.transform.position = fruit.Hull.bounds.center;
            fruit.GetComponent<XRGrabInteractable>().enabled = false;
            var body = fruit.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.detectCollisions = false;
            foreach (var c in fruit.GetComponentsInChildren<Collider>()) c.enabled = false;
            fruit.transform.SetParent(pivot.transform, true);
            _samples.Add(pivot);
            _feedStarts.Add(pivot.transform.localPosition);
            _feedRotations.Add(Quaternion.identity);
        }
        _hopper.RemoveRange(0, count);
        _fruitCount = count;
        Color tint = mixture / count;
        tint.a = 1f;
        _pulpMaterial.color = tint;
        GameSaver.RequestSave();
    }

    static Vector3 RestPosition(int i) => new Vector3((i % 2 - 0.5f) * 0.09f,
        0.3605f + i / 4 * 0.084f, (i / 2 % 2 - 0.5f) * 0.09f);

    public void SaveHopper(List<HopperFruitSave> saved)
    {
        foreach (var fruit in _hopper)
        {
            if (!IsAvailable(fruit)) continue;
            // Spawned fruit has a centred pivot, including when the harvested mesh had an offset.
            saved.Add(new HopperFruitSave { compactHopper = true, crop = fruit.CropName, price = fruit.Price,
                position = transform.InverseTransformPoint(fruit.Hull.bounds.center),
                rotation = Quaternion.Inverse(transform.rotation) * fruit.transform.rotation });
        }
    }

    public void RestoreHopper(List<HopperFruitSave> saved)
    {
        if (saved == null) return;
        foreach (var item in saved)
        {
            var crop = CropCatalog.Find(item.crop);
            if (crop != null) _hopper.Add(Fruit.Spawn(crop, item.price, transform.TransformPoint(item.compactHopper ? item.position : RestPosition(_hopper.Count)),
                transform.rotation * item.rotation));
        }
        RefreshCounter();
    }

    void ReleaseLegacyStock()
    {
        // Older saves represented unprocessed fruit by counts, without a pose or sale price.
        foreach (var pair in _stock)
        {
            var crop = CropCatalog.Find(pair.Key);
            for (int i = 0; i < pair.Value; i++)
                _hopper.Add(Fruit.Spawn(crop, crop.BasePrice, transform.TransformPoint(RestPosition(_hopper.Count)), transform.rotation));
        }
        _fruitCount = 0;
        _stock.Clear();
    }

    static double Weight(string crop, int count) => (double)count / CropCatalog.Find(crop).Tier;

    string DrawCrop()
    {
        double total = 0;
        foreach (var pair in _stock) total += Weight(pair.Key, pair.Value);
        double pick = Random.value * total;
        string last = null;
        foreach (var pair in _stock)
        {
            last = pair.Key;
            pick -= Weight(pair.Key, pair.Value);
            if (pick < 0) break;
        }
        return last;
    }

    void FinishBatch()
    {
        for (int i = 0; i < _fruitCount / FruitsPerPacket; i++) _outputs.Enqueue(DrawCrop());
        int toProcess = PacketsWaiting * FruitsPerPacket;
        _fruitCount -= toProcess;
        foreach (string crop in new List<string>(_stock.Keys))
        {
            int used = Mathf.Min(toProcess, _stock[crop]);
            _stock[crop] -= used;
            if (_stock[crop] == 0) _stock.Remove(crop);
            toProcess -= used;
            if (toProcess == 0) break;
        }
        TurnDegrees = Crushed = 0f;
        ReleaseLegacyStock();
        RefreshSamples();
        RefreshCounter();
        GameSaver.RequestSave();
    }

    void TryDispense()
    {
        if (Outlet == null || ShopBoard.Instance == null) return;
        // Build a short stack so a three-packet batch can leave the machine unattended.
        for (int layer = 0; layer < 5; layer++)
        {
            Vector3 end = Outlet.position + Outlet.up * (0.009f * layer);
            if (Physics.CheckBox(end - Outlet.up * 0.002f, new Vector3(0.041f, 0.005f, 0.061f),
                Outlet.rotation, ~0, QueryTriggerInteraction.Ignore)) continue;
            var packet = ShopBoard.Instance.SpawnPacket(_outputs.Peek(), true, _packetStart);
            if (packet == null) return;
            _sliding = packet.GetComponent<Rigidbody>();
            _packetGrab = packet.GetComponent<XRGrabInteractable>();
            _packetGrab.enabled = false;
            _sliding.isKinematic = true;
            _sliding.detectCollisions = false;
            _slideEnd = end;
            _slideTime = 0f;
            GreenhouseAudio.Play("Paper", _packetStart.position, .38f);
            _outputs.Dequeue();
            GameSaver.RequestSave();
            return;
        }
    }

    void AdvancePacket()
    {
        _slideTime += Time.deltaTime;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_slideTime / 0.62f));
        _sliding.position = Vector3.Lerp(_packetStart.position, _slideEnd, t);
        if (_slideTime < 0.62f) return;
        _sliding.detectCollisions = true;
        _sliding.isKinematic = false;
        _packetGrab.enabled = true;
        _sliding = null;
        RefreshCounter();
    }

    public void ClearStock()
    {
        _stock.Clear();
        _fruitCount = 0;
        _outputs.Clear();
        TurnDegrees = Crushed = 0f;
        RefreshSamples();
        RefreshCounter();
    }

    public void LoadStock(string cropName, int count)
    {
        if (count <= 0 || CropCatalog.Find(cropName) == null) return;
        _stock.TryGetValue(cropName, out int previous);
        _fruitCount += count - previous;
        _stock[cropName] = count;
    }

    public void RestoreBatch(float turn, float crushed, string output, int waiting, List<string> queue)
    {
        TurnDegrees = _fruitCount >= FruitsPerPacket ? Mathf.Clamp(turn * TurnsPerBatch, -BatchDegrees, BatchDegrees) : 0f;
        Crushed = _fruitCount >= FruitsPerPacket ? Mathf.Clamp01(Mathf.Max(crushed, Mathf.Abs(TurnDegrees) / BatchDegrees)) : 0f;
        _outputs.Clear();
        if (queue != null)
            foreach (string crop in queue)
                if (CropCatalog.Find(crop) != null) _outputs.Enqueue(crop);
        if (_outputs.Count == 0 && waiting > 0 && !string.IsNullOrEmpty(output) && CropCatalog.Find(output) != null)
            for (int i = 0; i < waiting; i++) _outputs.Enqueue(output);
        if (Crushed == 0) ReleaseLegacyStock();
        _wheelDegrees = TurnDegrees;
        if (_rotor != null) PoseDrive();
        if (Mathf.Abs(TurnDegrees) >= BatchDegrees && PacketsWaiting == 0) FinishBatch();
        else { RefreshSamples(); RefreshCounter(); }
    }

    void RefreshSamples()
    {
        if (_pulp == null) return;
        foreach (var sample in _samples) { sample.SetActive(false); Destroy(sample); }
        _samples.Clear();
        _feedStarts.Clear();
        _feedRotations.Clear();
        Color mixture = Color.black;
        int processed = _fruitCount / FruitsPerPacket * FruitsPerPacket;
        foreach (var pair in _stock)
        {
            int used = Mathf.Min(processed, pair.Value);
            mixture += CropPalette.Fruit(pair.Key) * used;
            processed -= used;
            for (int i = 0; i < pair.Value; i++)
            {
                var sample = new GameObject(pair.Key);
                sample.transform.SetParent(transform, false);
                var crop = CropCatalog.Find(pair.Key);
                Fruit.CreateVisual(crop, sample.transform, Fruit.SizeFor(crop) / transform.lossyScale.x);
                _feedStarts.Add(RestPosition(_samples.Count));
                _feedRotations.Add(Quaternion.identity);
                _samples.Add(sample);
            }
        }
        Color color = mixture / Mathf.Max(1, _fruitCount / FruitsPerPacket * FruitsPerPacket);
        color.a = 1f;
        _pulpMaterial.color = color;
        PoseContents();
    }

    void PoseContents()
    {
        int processed = _fruitCount / FruitsPerPacket * FruitsPerPacket;
        float phase = _wheelDegrees * Mathf.Deg2Rad;
        for (int i = 0; i < _samples.Count; i++)
        {
            var sample = _samples[i].transform;
            float fraction = i < processed ? Crushed : 0f;
            float feed = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(i % 3 * 0.06f, 0.36f + i % 3 * 0.06f, fraction));
            float squash = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.36f + i % 3 * 0.06f, 0.78f + i % 3 * 0.06f, fraction));
            Vector3 top = _feedStarts[i];
            Vector3 bottom = new Vector3(Mathf.Sin(i * 2.4f) * 0.078f, 0.14f, Mathf.Sin(phase + i) * 0.028f);
            // Bring the intact fruit to the hub, crush it against the paddles, then feed it into the drum.
            var atPaddles = new Vector3(top.x * 0.45f, 0.338f, top.z * 0.45f);
            float discharge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, squash));
            sample.localPosition = Vector3.Lerp(Vector3.Lerp(top, atPaddles, feed), bottom, discharge);
            sample.localRotation = Quaternion.AngleAxis(feed * _wheelDegrees, Vector3.right) * _feedRotations[i];
            sample.localScale = new Vector3(1 + 0.3f * squash, 1 - 0.7f * squash, 1) * (1 - squash);
        }
        float fill = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.36f, 0.82f, Crushed))
            * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.90f, 1f, Crushed)));
        _pulp.gameObject.SetActive(fill > 0f);
        if (fill <= 0f) return;
        // Cross-section grows in two directions. Their product scales with the fruit count.
        float batches = Mathf.Min((float)processed / FruitsPerPacket, 5f);
        float spread = Mathf.Pow(batches, 0.25f);
        float height = 0.046f * (batches / spread) * fill;
        float width = 0.118f * spread * Mathf.Sqrt(fill);
        _pulp.localScale = new Vector3(0.213f * Mathf.Sqrt(fill), height, width);
        _pulp.localPosition = new Vector3(0, 0.107f + height * 0.5f, 0);
        for (int i = 0; i < _rest.Length; i++)
        {
            var v = _rest[i];
            float ripple = Mathf.Sin(v.x * 10f + v.z * 5f - phase * 3f);
            v.y += ripple * 0.12f * Mathf.Clamp01(v.y + 0.5f);
            v.z += Mathf.Cos(phase * 2f + v.x * 8f) * 0.045f;
            _deformed[i] = v;
        }
        _pulpMesh.vertices = _deformed;
        _pulpMesh.RecalculateNormals();
        _pulpMesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        if (_pulpMesh != null) Destroy(_pulpMesh);
        if (_pulpMaterial != null) Destroy(_pulpMaterial);
    }

    void RefreshCounter()
    {
        if (_counter == null) return;
        if (PacketsWaiting > 0 || _sliding != null)
        {
            _counter.text = "Выдача пакетиков: " + (PacketsWaiting + (_sliding != null ? 1 : 0));
            return;
        }
        var lines = new List<string>();
        var counts = new Dictionary<string, int>(_stock);
        foreach (var fruit in _hopper)
            if (IsAvailable(fruit)) { counts.TryGetValue(fruit.CropName, out int n); counts[fruit.CropName] = n + 1; }
        foreach (var pair in counts) lines.Add(pair.Key + " × " + pair.Value);
        int count = _fruitCount > 0 ? _fruitCount : _hopper.Count;
        lines.Add(count < FruitsPerPacket ? "Добавьте плодов: " + (FruitsPerPacket - count) : "Пакетиков: " + count / FruitsPerPacket + "   Помол: " + Percent() + "%");
        _counter.text = string.Join("\n", lines);
    }
}
