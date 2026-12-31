/// <summary>Input gate phases while a boss entrance takes over the game view.</summary>
public enum BossEntranceCinematicPhase
{
    /// <summary>No cinematic camera/input override is active.</summary>
    None,
    /// <summary>Gameplay input is gated, but the runtime core drives the view from the mouse (look-only window).</summary>
    LookOnly,
    /// <summary>Gameplay input is gated and the runtime core owns the camera exclusively (no player look).</summary>
    Exclusive,
}

/// <summary>
/// Shared input gate while a boss entrance takes over the game view.
/// <para>
/// <see cref="IsPlaying"/> stays the master switch: legacy entrances (TF04BossEntranceCinematic) only assign
/// <c>IsPlaying = true/false</c>, and every direct assignment clears <see cref="Phase"/> back to
/// <see cref="BossEntranceCinematicPhase.None"/> so legacy entrances never gain look/camera ownership.
/// Newer runtime cores (After Thunder) additionally choose whether the player may still look around or whether
/// the camera is fully exclusive through <see cref="BeginLookOnly"/> / <see cref="BeginExclusive"/> and release with <see cref="End"/>.
/// </para>
/// </summary>
public static class BossEntranceCinematicState
{
    private static bool isPlaying;

    /// <summary>Current camera/input phase. Never non-None while <see cref="IsPlaying"/> is false.</summary>
    public static BossEntranceCinematicPhase Phase { get; private set; }

    /// <summary>
    /// Master input gate. Legacy callers may keep assigning true/false; any direct assignment
    /// clears the phase so a legacy entrance never gains camera ownership and a previous
    /// cinematic can never leak its phase into gameplay. Use <see cref="BeginLookOnly"/>,
    /// <see cref="BeginExclusive"/> and <see cref="End"/> to drive a phased entrance.
    /// </summary>
    public static bool IsPlaying
    {
        get => isPlaying;
        internal set
        {
            isPlaying = value;
            Phase = BossEntranceCinematicPhase.None;
        }
    }

    /// <summary>True only during a look-only window: gameplay input stays gated while the runtime core reads the mouse to drive the view.</summary>
    public static bool AllowsLook => isPlaying && Phase == BossEntranceCinematicPhase.LookOnly;

    /// <summary>True only while the runtime core owns the camera exclusively.</summary>
    public static bool ExclusiveCamera => isPlaying && Phase == BossEntranceCinematicPhase.Exclusive;

    /// <summary>Enter the cinematic in look-only mode (player movement/actions gated, runtime core drives view from mouse).</summary>
    internal static void BeginLookOnly()
    {
        Phase = BossEntranceCinematicPhase.LookOnly;
        isPlaying = true;
    }

    /// <summary>Enter the cinematic with exclusive camera ownership (no player look input).</summary>
    internal static void BeginExclusive()
    {
        Phase = BossEntranceCinematicPhase.Exclusive;
        isPlaying = true;
    }

    /// <summary>Release the cinematic and clear the phase back to None.</summary>
    internal static void End()
    {
        isPlaying = false;
        Phase = BossEntranceCinematicPhase.None;
    }

    /// <summary>Static state must not survive a Play Mode restart when domain reload is disabled.</summary>
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        isPlaying = false;
        Phase = BossEntranceCinematicPhase.None;
    }
}
