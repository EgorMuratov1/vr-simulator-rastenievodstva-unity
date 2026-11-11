using UnityEngine;

/// <summary>Инструмент ухода: удобрение, секатор, опрыскиватель. Срабатывает при касании грядки.</summary>
public class CareTool : MonoBehaviour
{
    public CareAction Action = CareAction.Feed;

    [Tooltip("Сколько применений осталось. -1 — без ограничения (секатор)")]
    public int Uses = -1;

    public bool HasUses => Uses != 0;

    public void Consume()
    {
        if (Uses > 0) Uses--;
    }
}
