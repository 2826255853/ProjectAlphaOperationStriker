using System;
using UnityEngine;

namespace AlphaStriker.Cinematics
{
    [DisallowMultipleComponent]
    public sealed class AfterThunderScenery : MonoBehaviour
    {
        public const string RootName = "After Thunder Scenery";
        public enum Slot
        {
            None, PendantPivot, WallFarSurface, WallNearSurface, WallFarHit, WallNearHit,
            Canopy, Facade, Lane, LooseChip, LooseSlag, LoadingBay, Gantry, WarningBeacon
        }

        [Serializable]
        public sealed class Item
        {
            public string batch, key, prefabGuid, action, objectId, rendererPath;
            public int rendererIndex;
            public bool preview;
            public Vector3 position, scale;
            public Quaternion rotation;
            public Transform instance, target, previousBinding, hit, previousHit;
            public Slot slot;
            public Renderer original;
            public bool originalEnabled;
            public Material[] originalMaterials;
            public string appliedAppearance;
        }

        [Serializable]
        public sealed class Sample
        {
            public string objectId, rendererPath;
            public int rendererIndex;
            public Renderer renderer;
        }

        [HideInInspector] public Item[] items = Array.Empty<Item>();
        [HideInInspector] public Sample[] samples = Array.Empty<Sample>();

        public static Transform GetBinding(AfterThunderBindings bindings, Slot slot) => slot switch
        {
            Slot.PendantPivot => bindings.pendantPivot,
            Slot.WallFarSurface => bindings.wallFarAnchor,
            Slot.WallNearSurface => bindings.wallNearAnchor,
            Slot.WallFarHit => bindings.wallFarHit,
            Slot.WallNearHit => bindings.wallNearHit,
            Slot.Canopy => bindings.canopy,
            Slot.Facade => bindings.facade,
            Slot.Lane => bindings.laneScenery,
            Slot.LooseChip => bindings.looseChip,
            Slot.LooseSlag => bindings.looseSlag,
            Slot.LoadingBay => bindings.loadingBay,
            Slot.Gantry => bindings.gantry,
            Slot.WarningBeacon => bindings.warningBeacon,
            _ => null
        };

        public static void SetBinding(AfterThunderBindings bindings, Slot slot, Transform value)
        {
            switch (slot)
            {
                case Slot.PendantPivot: bindings.pendantPivot = value; break;
                case Slot.WallFarSurface: bindings.wallFarAnchor = value; break;
                case Slot.WallNearSurface: bindings.wallNearAnchor = value; break;
                case Slot.WallFarHit: bindings.wallFarHit = value; break;
                case Slot.WallNearHit: bindings.wallNearHit = value; break;
                case Slot.Canopy: bindings.canopy = value; break;
                case Slot.Facade: bindings.facade = value; break;
                case Slot.Lane: bindings.laneScenery = value; break;
                case Slot.LooseChip: bindings.looseChip = value; break;
                case Slot.LooseSlag: bindings.looseSlag = value; break;
                case Slot.LoadingBay: bindings.loadingBay = value; break;
                case Slot.Gantry: bindings.gantry = value; break;
                case Slot.WarningBeacon: bindings.warningBeacon = value; break;
            }
        }

        public static Slot ImpactSlot(Slot surface) => surface switch
        {
            Slot.WallFarSurface => Slot.WallFarHit,
            Slot.WallNearSurface => Slot.WallNearHit,
            _ => Slot.None
        };
    }
}
