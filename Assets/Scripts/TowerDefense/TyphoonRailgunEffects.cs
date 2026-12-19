using UnityEngine;

/// <summary>台风电磁炮炮口闪光，沿用飓风的逐发动画事件。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(HurricaneDroneUnit))]
public sealed class TyphoonRailgunEffects : MonoBehaviour
{
    private HurricaneDroneUnit unit;
    private Light muzzleFlash;
    private float flashEndsAt;

    private void OnEnable()
    {
        unit = GetComponent<HurricaneDroneUnit>();
        unit.ShotFired += OnShot;
    }

    private void OnDisable()
    {
        if (unit != null) unit.ShotFired -= OnShot;
        if (muzzleFlash != null) muzzleFlash.enabled = false;
    }

    private void OnShot(HurricaneDroneUnit source)
    {
        if (!source.muzzle) return;
        if (!muzzleFlash)
        {
            var child = new GameObject("60mm Railgun Muzzle Flash");
            child.transform.SetParent(source.muzzle, false);
            muzzleFlash = child.AddComponent<Light>();
            muzzleFlash.color = new Color(.42f, .58f, .72f);
            muzzleFlash.range = 4f;
        }
        flashEndsAt = Time.time + .065f;
        muzzleFlash.intensity = 4f;
        muzzleFlash.enabled = true;
    }

    private void LateUpdate()
    {
        if (muzzleFlash) muzzleFlash.enabled = Time.time < flashEndsAt;
    }
}
