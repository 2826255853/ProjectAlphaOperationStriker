using UnityEngine;

/// <summary>Presentation entry points for the two four-tube pods on the remote station.</summary>
[DisallowMultipleComponent]
public sealed class TF04AirMissileEffects : MonoBehaviour
{
    [SerializeField] private Transform[] leftSockets, rightSockets;
    [SerializeField] private TF04AirMissile shot;
    [SerializeField] private TF04GroundMissileBurst ejection;
    private int leftIndex, rightIndex;

    [ContextMenu("预览左侧防空导弹")]
    private void PreviewLeft() => Preview(leftSockets, ref leftIndex);

    [ContextMenu("预览右侧防空导弹")]
    private void PreviewRight() => Preview(rightSockets, ref rightIndex);

    private void Preview(Transform[] sockets, ref int index)
    {
        if (sockets == null || sockets.Length == 0 || !sockets[index]) return;
        Transform tube = sockets[index];
        Fire(sockets, ref index, tube.position + tube.forward * 34f + Vector3.up * 19f);
    }

    public void FireLeft(Vector3 airPoint) => Fire(leftSockets, ref leftIndex, airPoint);
    public void FireRight(Vector3 airPoint) => Fire(rightSockets, ref rightIndex, airPoint);

    private void Fire(Transform[] sockets, ref int index, Vector3 point)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale <= 0f ||
            BossEntranceCinematicState.IsPlaying || !shot || !ejection || sockets == null || sockets.Length == 0) return;
        Transform tube = sockets[index];
        if (!tube || !tube.gameObject.activeInHierarchy) return;
        Instantiate(ejection, tube.position, tube.rotation).Play();
        Instantiate(shot, tube.position, tube.rotation).Launch(transform, point);
        index = (index + 1) % sockets.Length;
    }
}
