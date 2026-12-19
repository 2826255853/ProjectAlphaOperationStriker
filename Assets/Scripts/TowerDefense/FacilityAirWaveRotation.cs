using UnityEngine;

/// <summary>Alternates the front entrance for the facility's first air raid between matches.</summary>
[DisallowMultipleComponent]
public sealed class FacilityAirWaveRotation : MonoBehaviour
{
    public const int FirstAirWave = 7;

    private const string NextSideKey = "DoubleLayerFacility.WaveTwoAirFrontRight";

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

        bool useRight = PlayerPrefs.GetInt(NextSideKey) != 0;
        frontLeft.SetWaveEnabled(FirstAirWave, !useRight);
        frontRight.SetWaveEnabled(FirstAirWave, useRight);
        PlayerPrefs.SetInt(NextSideKey, useRight ? 0 : 1);
        PlayerPrefs.Save();
    }
}
