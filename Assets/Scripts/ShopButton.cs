using System;
using UnityEngine;

/// <summary>Кнопка на доске магазина: нажимается лучом контроллера и кнопкой A/X (см. HarvestInput).</summary>
public class ShopButton : MonoBehaviour
{
    public TextMesh Label;
    public Func<string> Text;
    public Action OnPress;

    Vector3 _restPosition;
    float _pressedAt = float.NegativeInfinity;
    const float Travel = 0.012f;
    const float PressTime = 0.045f;
    const float ReleaseTime = 0.12f;

    void Awake() => _restPosition = transform.localPosition;

    void Update()
    {
        if (float.IsNegativeInfinity(_pressedAt)) return;
        float elapsed = Time.unscaledTime - _pressedAt;
        float amount = elapsed < PressTime ? elapsed / PressTime : 1f - (elapsed - PressTime) / ReleaseTime;
        transform.localPosition = _restPosition + Vector3.forward * (Travel * Mathf.SmoothStep(0f, 1f, amount));
        if (elapsed >= PressTime + ReleaseTime) _pressedAt = float.NegativeInfinity;
    }

    public void Press()
    {
        _pressedAt = Time.unscaledTime;
        OnPress?.Invoke();
    }
}
