using System;
using UnityEngine;

/// <summary>Кнопка на доске магазина: нажимается лучом контроллера и кнопкой A/X (см. HarvestInput).</summary>
public class ShopButton : MonoBehaviour
{
    public TextMesh Label;
    public Func<string> Text;
    public Action OnPress;

    public void Press()
    {
        if (OnPress != null) OnPress();
    }
}
