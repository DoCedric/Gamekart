using System;

/// <summary>
/// What a kart is doing right now, as combinable flags. Read it from KartMotor.State.
/// Several flags are set at once, e.g. Moving | Accelerating | Grounded.
/// Used by KartVfxSwitch to turn effects on and off; anything else (sound, UI) may read it too.
/// </summary>
[Flags]
public enum KartState
{
    None = 0,

    /// <summary>The motor is off: selection screen, or held at the start line.</summary>
    Display = 1 << 0,
    /// <summary>Driving, but (nearly) standing still.</summary>
    Idle = 1 << 1,
    /// <summary>Driving forward or backward faster than the idle threshold.</summary>
    Moving = 1 << 2,
    /// <summary>Throttle held.</summary>
    Accelerating = 1 << 3,
    /// <summary>Brake held while still rolling forward.</summary>
    Braking = 1 << 4,
    /// <summary>Rolling backward.</summary>
    Reversing = 1 << 5,
    /// <summary>A boost is lifting the kart over its normal top speed.</summary>
    Boosting = 1 << 6,
    /// <summary>Sliding sideways faster than the slide threshold (low grip, sharp turns).</summary>
    Sliding = 1 << 7,
    /// <summary>On the ground.</summary>
    Grounded = 1 << 8,
    /// <summary>In the air.</summary>
    Airborne = 1 << 9,
}
