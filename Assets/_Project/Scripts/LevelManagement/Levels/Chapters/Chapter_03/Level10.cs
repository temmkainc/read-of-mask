using Cysharp.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Chapter 03's yard: the player steps out of their entrance and walks down the street to the
/// kiosk at its end, where the granny sells food. Sits on the yard's root (Yard_FromChapter02),
/// with the kiosk (KioskStandBuilder) under it.
/// </summary>
public class Level10 : LevelBase
{
    private bool _batched;

    public override void Begin()
    {
        base.Begin();
        Debug.Log("Level 10 started!");

        // the yard and the kiosk are many small pieces - batch the fixed ones once, while the load hides it
        if (!_batched)
        {
            _batched = true;
            int count = StaticGeometryBatcher.Combine(gameObject);
            Debug.Log($"Level 10: static-batched {count} meshes.");
        }
    }

    protected override async UniTask BeforeCompleteAsync()
    {
        await base.BeforeCompleteAsync();
        Debug.Log("Level 10 deactivated!");
    }
}
