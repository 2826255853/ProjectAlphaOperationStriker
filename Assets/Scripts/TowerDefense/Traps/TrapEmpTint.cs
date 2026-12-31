using System.Collections.Generic;
using UnityEngine;

/// <summary>Overrides model material slots while the trap is inside one or more EMP fields.</summary>
internal sealed class TrapEmpTint
{
    private readonly Material tint;
    private readonly Dictionary<Renderer, Material[]> originals = new();
    private readonly List<Renderer> renderers = new();
    private readonly List<Material> slots = new();

    internal TrapEmpTint(Material tint) => this.tint = tint;

    internal void Apply(TrapInstance trap)
    {
        if (!tint) return;
        trap.GetComponentsInChildren(true, renderers);
        foreach (Renderer renderer in renderers)
        {
            if (renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
            renderer.GetSharedMaterials(slots);
            originals.TryGetValue(renderer, out Material[] original);
            bool changed = false;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == tint) continue;
                changed |= slots[i] != null;
            }
            if (!changed) continue;

            // Branch upgrades can swap renderers or assign their own materials during suppression.
            var updated = new Material[slots.Count];
            for (int i = 0; i < slots.Count; i++)
            {
                updated[i] = slots[i] == tint && original != null && i < original.Length
                    ? original[i] : slots[i];
                if (updated[i]) slots[i] = tint;
            }
            originals[renderer] = updated;
            renderer.SetSharedMaterials(slots);
        }
    }

    internal void Restore()
    {
        foreach (var entry in originals)
        {
            Renderer renderer = entry.Key;
            if (!renderer) continue;
            renderer.GetSharedMaterials(slots);
            for (int i = 0; i < slots.Count && i < entry.Value.Length; i++)
                if (slots[i] == tint) slots[i] = entry.Value[i];
            renderer.SetSharedMaterials(slots);
        }
        originals.Clear();
        renderers.Clear();
        slots.Clear();
    }
}
