using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class SaleCrate : MonoBehaviour
{
    const float RestHeight = .248f, ConfirmAngle = 51f, CycleDuration = 1.55f;
    static readonly Vector3 Knob = new Vector3(.053f,.086f,-.043f);
    readonly List<Fruit> load = new List<Fruit>();
    readonly List<Delivery> deliveries = new List<Delivery>();
    readonly List<Transform> drums = new List<Transform>();
    readonly RaycastHit[] supports = new RaycastHit[24];
    Transform model, pan, lever, hand;
    TextMesh receipt;
    AudioSource speaker;
    AudioClip click, bell;
    HapticImpulsePlayer haptics;
    XRSimpleInteractable interactable;
    long quote, drumTarget = -1;
    float depression, springVelocity, leverAngle, startingAngle, handAngle, clock, receiptTime;
    bool cycling, latched;
    Vector3 handToKnob;
    struct Delivery
    {
        public Transform fruit;
        public Vector3 start, offset, end;
        public Quaternion rotation;
    }

    void Awake()
    {
        model = transform.Find("MarketScale");
        pan = model.Find("CopperPan");
        lever = model.Find("SaleLever");
        for (int i=0; i<3; i++) drums.Add(model.Find("Digit"+i));
        SetCounter(0);
        Surface(pan, "Pan bottom", new Vector3(0,.004f,0), new Vector3(.287f,.008f,.181f), Vector3.zero);
        for (int sign=-1; sign<=1; sign+=2)
        {
            Surface(pan,"Pan side", new Vector3(sign*.167f,.033f,0), new Vector3(.006f,.078f,.213f), new Vector3(0,0,-sign*41f));
            Surface(pan,"Pan end", new Vector3(0,.033f,sign*.106f), new Vector3(.344f,.066f,.006f), new Vector3(sign*32f,0,0));
            Surface(model,"Box side",new Vector3(sign*.164f,.061f,.222f),new Vector3(.01f,.12f,.14f),Vector3.zero);
            Surface(model,"Box end",new Vector3(0,.061f,.222f+sign*.070f),new Vector3(.33f,.12f,.010f),Vector3.zero);
        }
        Surface(model,"Box floor",new Vector3(0,.009f,.222f),new Vector3(.33f,.014f,.14f),Vector3.zero);
        Surface(model,"Case",new Vector3(0,.109f,0),new Vector3(.29f,.218f,.20f),Vector3.zero);
        var knob = lever.gameObject.AddComponent<SphereCollider>();
        knob.center = Knob; knob.radius = .032f;
        interactable = lever.gameObject.AddComponent<XRSimpleInteractable>();
        interactable.selectFilters.Add(new XRSelectFilterDelegate((interactor, _) =>
            !(interactor is XRSocketInteractor) && (interactor.transform == hand ||
            (!cycling && (interactor.transform.position-lever.TransformPoint(Knob)).sqrMagnitude < .10f*.10f))));
        interactable.selectEntered.AddListener(BeginPull);
        interactable.selectExited.AddListener(Release);
        speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake=false; speaker.spatialBlend=1f; speaker.minDistance=.85f; speaker.maxDistance=7f; speaker.dopplerLevel=0f;
        click=Resources.Load<AudioClip>("MarketScale/Ratchet"); bell=Resources.Load<AudioClip>("MarketScale/SaleBell");
        var label = new GameObject("Sale receipt");
        label.transform.SetParent(model,false);
        label.transform.localPosition = new Vector3(.063f,.055f,-.110f);
        receipt=label.AddComponent<TextMesh>();
        receipt.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.GetComponent<MeshRenderer>().sharedMaterial=receipt.font.material;
        receipt.anchor=TextAnchor.MiddleCenter; receipt.alignment=TextAlignment.Center;
        receipt.characterSize=.00094f; receipt.fontSize=64; receipt.color=new Color(1f,.84f,.57f);
        receipt.text="ПРОДАЖА";
    }

    static void Surface(Transform parent,string name,Vector3 position,Vector3 size,Vector3 angles)
    {
        var obj=new GameObject(name); obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position; obj.transform.localEulerAngles=angles;
        var box=obj.AddComponent<BoxCollider>(); box.size=size; box.contactOffset=.001f;
    }

    void BeginPull(SelectEnterEventArgs args)
    {
        hand=args.interactorObject.transform;
        haptics=hand.GetComponentInParent<HapticImpulsePlayer>();
        handToKnob = model.InverseTransformVector(lever.TransformPoint(Knob) - hand.position);
        handAngle=HandAngle(); startingAngle=leverAngle;
    }
    void Release(SelectExitEventArgs args)
    {
        if (args.interactorObject.transform!=hand) return;
        hand=null; haptics=null;
    }
    float HandAngle()
    {
        Vector3 p=model.InverseTransformPoint(hand.position)+handToKnob-lever.localPosition;
        return Mathf.Atan2(-p.z,p.y)*Mathf.Rad2Deg;
    }

    void OnTriggerStay(Collider other)
    {
        var fruit=other.GetComponentInParent<Fruit>();
        if (fruit==null || cycling || load.Contains(fruit) || !IsOnPan(fruit)) return;
        load.Add(fruit);
        if (click!=null) speaker.PlayOneShot(click,.50f);
        GameSaver.RequestSave();
    }

    public bool IsOnPan(Fruit fruit)
    {
        if (fruit==null || fruit.Used || fruit.Hull==null || cycling || !fruit.gameObject.activeInHierarchy) return false;
        if (CarryBasket.Instance != null && CarryBasket.Instance.Contains(fruit)) return false;
        var grab=fruit.GetComponent<XRGrabInteractable>();
        if (grab!=null && grab.isSelected) return false;
        var p=pan.InverseTransformPoint(fruit.Hull.bounds.center);
        if (Mathf.Abs(p.x)>.19f || Mathf.Abs(p.z)>.125f || p.y<.005f || p.y>.27f) return false;
        var rb=fruit.GetComponent<Rigidbody>();
        if (rb!=null && Mathf.Abs(rb.linearVelocity.y)>.4f) return false;
        // A fruit passing through the air over the tray has no weight on the scale.
        Bounds bounds = fruit.Hull.bounds;
        Vector3 footprint = new Vector3(bounds.extents.x*.42f,.002f,bounds.extents.z*.42f);
        int n = Physics.BoxCastNonAlloc(bounds.center,footprint,Vector3.down,supports,
            Quaternion.identity,bounds.extents.y+.012f,~0,QueryTriggerInteraction.Ignore);
        for (int i=0;i<n;i++)
        {
            var hit=supports[i].collider;
            if (hit.transform.IsChildOf(pan)) return true;
            var lower=hit.GetComponentInParent<Fruit>();
            if (lower!=null && lower!=fruit && !lower.Used && load.Contains(lower) &&
                lower.Hull.bounds.center.y<bounds.center.y && !lower.GetComponent<XRGrabInteractable>().isSelected)
                return true;
        }
        return false;
    }

    void RefreshLoad()
    {
        long sum=0;
        for (int i=load.Count-1;i>=0;i--)
        {
            if (IsOnPan(load[i])) sum+=load[i].Price;
            else { load.RemoveAt(i); GameSaver.RequestSave(); }
        }
        if (sum!=quote)
        {
            long change=sum-quote;
            receipt.text=(change>0 ? "+" : "")+change;
            receiptTime=.85f;
            springVelocity=Mathf.Clamp(springVelocity+(change>0 ? .043f : -.043f),-.08f,.08f);
        }
        quote=sum;
    }

    void LateUpdate()
    {
        if (hand == null) leverAngle = Mathf.MoveTowards(leverAngle,0,Time.deltaTime*175f);
        else if (Vector3.Distance(hand.position,lever.TransformPoint(Knob)) < .20f)
            leverAngle = Mathf.Clamp(startingAngle+Mathf.DeltaAngle(handAngle,HandAngle()),0,60);
        if (cycling) AdvanceDelivery();
        else
        {
            RefreshLoad();
            depression=Mathf.SmoothDamp(depression,Mathf.Min(.017f,load.Count*.0027f),ref springVelocity,.12f);
            float height = RestHeight-depression;
            if (Mathf.Abs(height-pan.localPosition.y) > .00001f) pan.localPosition = Vector3.up*height;
            SetCounter(quote);
            if (leverAngle<12) latched=false;
            if (!latched && hand!=null && leverAngle>=ConfirmAngle)
            {
                latched=true;
                if (!Commit()) { if (click!=null) speaker.PlayOneShot(click,.32f); haptics?.SendHapticImpulse(.12f,.035f); }
            }
        }
        lever.localRotation=Quaternion.AngleAxis(-leverAngle,Vector3.right);
        AnimateCounter();
        if (receiptTime>0 && (receiptTime-=Time.deltaTime)<=0) receipt.text="ПРОДАЖА";
    }

    void SetCounter(long amount)
    {
        if (amount==drumTarget) return;
        drumTarget=amount;
        int count=3;
        for (long n=amount/1000;n>0;n/=10) count++;
        while (drums.Count<count) drums.Add(Instantiate(drums[0],model));
        float width=.156f/count;
        for (int i=0;i<drums.Count;i++)
        {
            var d=drums[i]; d.gameObject.SetActive(i<count);
            if (i>=count) continue;
            d.localScale=new Vector3(width/.052f,1,1);
            d.localPosition=new Vector3((i-(count-1)*.5f)*width,.114f,-.104f);
        }
    }
    void AnimateCounter()
    {
        long digits=drumTarget;
        for (int i=drums.Count-1;i>=0;i--)
        {
            var d=drums[i]; if (!d.gameObject.activeSelf) continue;
            var angle=Quaternion.AngleAxis(-36f*(digits%10),Vector3.right);
            d.localRotation=Quaternion.RotateTowards(d.localRotation,angle,Time.deltaTime*(470f+i*45f));
            digits/=10;
        }
    }

    bool Commit()
    {
        var garden=GardenManager.Instance;
        if (load.Count==0 || garden==null || quote>int.MaxValue-(long)garden.Coins ||
            load.Count>long.MaxValue-garden.Sold) return false;
        for (int i=0;i<load.Count;i++)
        {
            var f=load[i];
            Vector3 center=f.Hull.bounds.center;
            var b=f.GetComponent<Rigidbody>(); var grab=f.GetComponent<XRGrabInteractable>();
            f.Used=true;
            if (grab!=null) grab.enabled=false;
            if (b!=null) { b.isKinematic=true; b.detectCollisions=false; b.interpolation=RigidbodyInterpolation.None; }
            foreach(var collider in f.GetComponentsInChildren<Collider>()) collider.enabled=false;
            var start=pan.InverseTransformPoint(center);
            deliveries.Add(new Delivery { fruit=f.transform,start=start,
                offset=Quaternion.Inverse(f.transform.rotation)*(f.transform.position-center),
                rotation=f.transform.rotation,end=new Vector3(Mathf.Clamp(start.x*.64f,-.111f,.111f),.044f,.223f) });
        }
        // Commit ownership and currency together; the following animation only presents the committed sale.
        garden.Sell((int)quote,load.Count);
        receipt.text="+"+quote; receiptTime=2.2f;
        if (bell!=null) speaker.PlayOneShot(bell,.65f);
        haptics?.SendHapticImpulse(.35f,.09f);
        load.Clear(); quote=0; cycling=true; clock=0;
        GameSaver.RequestSave();
        return true;
    }

    void AdvanceDelivery()
    {
        clock+=Time.deltaTime;
        float tip=Mathf.SmoothStep(0,64,Mathf.Clamp01(clock/.46f));
        if (clock>1.02f) tip=Mathf.SmoothStep(64,0,Mathf.InverseLerp(1.02f,CycleDuration,clock));
        pan.localRotation=Quaternion.AngleAxis(tip,Vector3.right);
        for (int i=0;i<deliveries.Count;i++)
        {
            var d=deliveries[i];
            if (d.fruit==null) continue;
            float t=Mathf.Clamp01((clock-.14f-.12f*i/Mathf.Max(1,deliveries.Count-1))/.67f);
            float slide=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.51f));
            var lip=new Vector3(d.start.x*.85f,.085f,.134f);
            Vector3 world=pan.TransformPoint(Vector3.Lerp(d.start,lip,slide));
            float fall=Mathf.InverseLerp(.51f,1,t);
            if (fall>0)
            {
                world=Vector3.Lerp(world,model.TransformPoint(d.end),fall);
                world+=model.up*(.21f*fall*(1-fall));
            }
            var rot=model.rotation*Quaternion.AngleAxis(150*t,Vector3.right)*Quaternion.Inverse(model.rotation)*d.rotation;
            d.fruit.SetPositionAndRotation(world+rot*d.offset,rot);
            if (t>=1) Destroy(d.fruit.gameObject);
        }
        if (clock>.75f) SetCounter(0);
        if (clock<CycleDuration) return;
        deliveries.Clear(); cycling=false; depression=0; springVelocity=0;
        pan.localPosition=Vector3.up*RestHeight; pan.localRotation=Quaternion.identity;

    }

    public void RestoreFruit(CropInfo crop, int price, Vector3 localCenter, Quaternion localRotation)
    {
        var fruit=Fruit.Spawn(crop,price,pan.TransformPoint(localCenter),model.rotation*localRotation);
        load.Add(fruit);
    }
    public ScaleFruitSave SaveFruit(Fruit fruit)
    {
        return new ScaleFruitSave { crop=fruit.CropName,price=fruit.Price,
            position=pan.InverseTransformPoint(fruit.Hull.bounds.center),
            rotation=Quaternion.Inverse(model.rotation)*fruit.transform.rotation };
    }

    void OnDisable()
    {
        hand=null; haptics=null;
        foreach (var d in deliveries) if (d.fruit!=null) Destroy(d.fruit.gameObject);
        deliveries.Clear(); cycling=false; latched=false; leverAngle=0;
        if (pan!=null) pan.localRotation=Quaternion.identity;
    }
}
