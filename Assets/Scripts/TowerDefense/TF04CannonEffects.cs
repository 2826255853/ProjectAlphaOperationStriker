using UnityEngine;

[DisallowMultipleComponent]
public sealed class TF04CannonEffects : MonoBehaviour
{
    [SerializeField] private Transform[] muzzles;
    [SerializeField] private Transform[] outlets;
    [SerializeField] private Transform[] slides;
    [SerializeField] private TF04CannonFlash effectPrefab;
    [SerializeField, Min(1)] private int burstLength = 12;
    [SerializeField, Min(.05f)] private float interval = .094f;
    [SerializeField, Min(0f)] private float entranceDelay = 3.85f;

    private readonly TF04CannonFlash[] effects = new TF04CannonFlash[2];
    private readonly Vector3[] closed = new Vector3[2];
    private readonly float[] slideUntil = new float[2];
    private int remaining;
    private int nextSide;
    private float nextShot;

    private void Awake()
    {
        for (int i = 0; i < slides.Length; i++) closed[i] = slides[i].localPosition;
    }

    private void Start()
    {
        // TODO(确认): 默认在登场电磁炮演出后接一次双管交替短点射。
        if (TryGetComponent(out EnemyInstance enemy) && enemy.Resolution == EnemyInstance.ResolutionState.Alive)
        {
            remaining = burstLength;
            nextShot = Time.time + entranceDelay;
        }
    }

    [ContextMenu("预览机炮短点射")]
    public void PlayBurst()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        remaining = burstLength;
        nextShot = Time.time;
    }

    public void CancelBurst() => remaining = 0;

    private void LateUpdate()
    {
        for (int i = 0; i < slides.Length; i++)
        {
            if (slideUntil[i] <= 0f) continue;
            float t = Mathf.Clamp01((slideUntil[i] - Time.time) / .096f);
            slides[i].localPosition = closed[i] + Vector3.up * Mathf.SmoothStep(0f, .13f, t);
            if (t <= 0f) slideUntil[i] = 0f;
        }
        if (remaining == 0 || Time.timeScale == 0f || Time.time < nextShot) return;
        Fire();
        remaining--;
        nextShot = Mathf.Max(nextShot + interval, Time.time);
    }

    public void Fire()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale == 0f) return;
        int side = nextSide;
        nextSide = 1 - side;
        slides[side].localPosition = closed[side] + Vector3.up * .13f;
        slideUntil[side] = Time.time + .137f;
        if (!effects[side]) effects[side] = Instantiate(effectPrefab, transform);
        effects[side].Emit(muzzles[side], outlets[side]);
    }

    private void OnDisable()
    {
        CancelBurst();
        for (int i = 0; i < slides.Length; i++)
        {
            slideUntil[i] = 0f;
            slides[i].localPosition = closed[i];
        }
        foreach (TF04CannonFlash flash in effects)
            if (flash) flash.Clear();
    }
}
