using System;

public interface IHighlightable
{
    bool CanHighlight(PlayerGrabbing grabbing);
    public string HintLabel => "Take";
    public float HintXOffset => 0f;
    public float HintYOffset => 0.3f;
    public float HintZOffset => 0f;
    /// <summary>The outline to light while it's looked at. Null: the first Outline on or under its collider.</summary>
    public Outline HighlightOutline => null;
    /// <summary>Where the hint hangs (plus the offsets). Null: the looked-at collider.</summary>
    public UnityEngine.Transform HintAnchor => null;
}