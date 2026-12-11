using System;
using UnityEngine;

/// <summary>
/// Level-complete condition met the moment a PassageDoor opens, so the next level is already
/// there behind the leaves. The level being left is destroyed only once the door has shut behind
/// the player (LevelManager waits for the door's OnPassed).
/// </summary>
public class PassageDoorOpenedCondition : MonoBehaviour, ILevelCompleteCondition
{
    [SerializeField] private PassageDoor _door;

    public event Action OnConditionMet;

    private void Awake()
    {
        _door.OnOpened += On_DoorOpened;
    }

    private void OnDestroy()
    {
        if (_door != null)
            _door.OnOpened -= On_DoorOpened;
    }

    private void On_DoorOpened()
    {
        OnConditionMet?.Invoke();
    }
}
