using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Release the basket's hold before XRI records the rigidbody state for the hand.
public class FruitGrab : XRGrabInteractable
{
    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        var fruit = GetComponent<Fruit>();
        if (fruit != null && fruit.StoredIn != null) fruit.StoredIn.Unpack(fruit);
        base.OnSelectEntering(args);
    }

    protected override void Detach()
    {
        var fruit = GetComponent<Fruit>();
        var basket = CarryBasket.Instance;
        if (fruit != null)
        {
            bool portable = basket != null && basket.Contains(fruit);
            var storage = portable ? null : FruitBasket.Find();
            if (portable || (storage != null && storage.Contains(fruit.Hull.bounds.center)))
            {
                var body = GetComponent<Rigidbody>();
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                if (portable && fruit.StoredIn == null) basket.TryStow(fruit);
                return;
            }
        }
        base.Detach();
    }
}

