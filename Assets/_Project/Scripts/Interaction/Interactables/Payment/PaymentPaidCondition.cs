using System;
using UnityEngine;

/// <summary>Ends a level once the player has paid at a payment point (and has been handed the goods).</summary>
public class PaymentPaidCondition : MonoBehaviour, ILevelCompleteCondition
{
    [SerializeField] private PaymentInteractable _payment;

    public event Action OnConditionMet;

    private void Awake()
    {
        if (_payment != null)
            _payment.OnPaid += On_Paid;
    }

    private void OnDestroy()
    {
        if (_payment != null)
            _payment.OnPaid -= On_Paid;
    }

    private void On_Paid() => OnConditionMet?.Invoke();
}
