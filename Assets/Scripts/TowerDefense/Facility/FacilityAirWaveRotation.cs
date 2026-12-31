using UnityEngine;

/// <summary>Keeps both front air entrances active from the first air raid.</summary>
[DisallowMultipleComponent]
public sealed class FacilityAirWaveRotation : MonoBehaviour
{
    public const int FirstAirWave = 7;

    [SerializeField] private EnemySpawnPoint frontLeft;
    [SerializeField] private EnemySpawnPoint frontRight;

    public EnemySpawnPoint FrontLeft => frontLeft;
    public EnemySpawnPoint FrontRight => frontRight;

    public void Configure(EnemySpawnPoint left, EnemySpawnPoint right)
    {
        frontLeft = left;
        frontRight = right;
    }

    private void Start()
    {
        if (frontLeft == null || frontRight == null) return;

        frontLeft.SetWaveEnabled(FirstAirWave, true);
        frontRight.SetWaveEnabled(FirstAirWave, true);
    }
}
