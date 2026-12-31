using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A rigid two-link manipulator with a swivelling base and independent torch wrist.</summary>
[Serializable]
public sealed class RepairStationArm
{
    public Transform yaw, shoulder, elbow, wrist, outlet;
    [NonSerialized] private Quaternion yawRest, shoulderRest, elbowRest, wristRest;
    [NonSerialized] private Transform workpiece;
    [NonSerialized] private Vector3 localContact;
    [NonSerialized] private RepairWeldEffect arc;

    public bool IsBound => yaw && shoulder && elbow && wrist && outlet;
    public bool Welding => arc != null && arc.IsVisible;

    public void CaptureRest()
    {
        yawRest = yaw.localRotation;
        shoulderRest = shoulder.localRotation;
        elbowRest = elbow.localRotation;
        wristRest = wrist.localRotation;
    }

    public void Rest()
    {
        yaw.localRotation = yawRest;
        shoulder.localRotation = shoulderRest;
        elbow.localRotation = elbowRest;
        wrist.localRotation = wristRest;
    }

    public void Stop()
    {
        Rest();
        arc?.Hide();
        workpiece = null;
    }

    public void BindContact(Transform part, Vector3 pointOnPart)
    {
        workpiece = part;
        localContact = pointOnPart;
    }

    // Pick the nearest visible rigid part once per accepted repair. The point then follows that part.
    public void BindContact(TrapInstance target, List<MeshRenderer> meshes, RepairContactSurfaces surfaces)
    {
        workpiece = target.transform;
        localContact = target.Definition.InstallBoundsCenter;
        Vector3 sample = shoulder.position;
        float best = float.PositiveInfinity;
        target.GetComponentsInChildren(false, meshes);
        foreach (var mesh in meshes)
        {
            if (!mesh.enabled || mesh.bounds.SqrDistance(sample) >= best
                || !mesh.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh || !surfaces) continue;
            var points = surfaces.PointsFor(filter.sharedMesh);
            if (points == null) continue;
            Matrix4x4 matrix = mesh.localToWorldMatrix;
            foreach (var point in points)
            {
                float distance = (matrix.MultiplyPoint3x4(point) - sample).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                workpiece = mesh.transform;
                localContact = point;
            }
        }
        if (float.IsPositiveInfinity(best) && target.TryGetComponent(out BoxCollider body))
            localContact = workpiece.InverseTransformPoint(body.ClosestPoint(sample));
        meshes.Clear();
    }

    public void Work(float blend, bool welding, float time, Vector3 up, Material effect)
    {
        Rest();
        if (!workpiece || blend <= 0f)
        {
            arc?.Hide();
            return;
        }
        Vector3 contact = workpiece.TransformPoint(localContact);
        Vector3 flat = Vector3.ProjectOnPlane(contact - yaw.position, up);
        Vector3 restFacing = Vector3.ProjectOnPlane(outlet.position - yaw.position, up);
        yaw.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(restFacing, flat, up), up) * yaw.rotation;

        // Keep a short arc gap. Long reaches stop at the links' actual combined length.
        Vector3 reach = contact - shoulder.position;
        Vector3 direction = reach.normalized;
        float upper = Vector3.Distance(shoulder.position, elbow.position);
        float fore = Vector3.Distance(elbow.position, wrist.position);
        float tool = Vector3.Distance(wrist.position, outlet.position);
        float distance = Mathf.Clamp(reach.magnitude - tool - .055f, Mathf.Abs(upper - fore) + .001f, upper + fore - .001f);
        float along = (upper * upper - fore * fore + distance * distance) / (2f * distance);
        Vector3 bend = Vector3.ProjectOnPlane(up, direction).normalized;
        Vector3 hinge = direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        shoulder.rotation = Quaternion.FromToRotation(elbow.position - shoulder.position, hinge) * shoulder.rotation;
        Vector3 wristGoal = shoulder.position + direction * distance;
        elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, wristGoal - elbow.position) * elbow.rotation;
        wrist.rotation = Quaternion.FromToRotation(outlet.position - wrist.position, contact - wrist.position) * wrist.rotation;

        yaw.localRotation = Quaternion.Slerp(yawRest, yaw.localRotation, blend);
        shoulder.localRotation = Quaternion.Slerp(shoulderRest, shoulder.localRotation, blend);
        elbow.localRotation = Quaternion.Slerp(elbowRest, elbow.localRotation, blend);
        wrist.localRotation = Quaternion.Slerp(wristRest, wrist.localRotation, blend);
        if (welding && effect)
        {
            if (arc == null) arc = new RepairWeldEffect(outlet, effect);
            arc.Show(outlet.position, contact, up, time);
        }
        else arc?.Hide();
    }
}

