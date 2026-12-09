using System;
using System.Collections.Generic;
using UnityEngine;

namespace VACAC
{
    /// <summary>
    /// A conveyor model plus calibration data measured in the editor
    /// (see Editor/VACACSetup.cs). calibIn/calibOut are the belt-surface
    /// start/end points in the model's own space.
    /// </summary>
    [Serializable]
    public class ConveyorType
    {
        public string displayName;
        public GameObject model;
        public Bounds bounds;
        public Vector3 calibIn;
        public Vector3 calibOut;
        public float scale = 1f;
        [Tooltip("Belt speed multiplier relative to the global speed.")]
        public float speedMultiplier = 1f;
    }

    [Serializable]
    public class ProductType
    {
        public string displayName;
        public GameObject model;
        public Bounds bounds;
        public float scale = 1f;

        public float HalfLength => 0.5f * Mathf.Max(bounds.size.x, bounds.size.z) * scale;
    }

    /// <summary>Holds every placeable conveyor and spawnable product.</summary>
    public class ConveyorCatalog : MonoBehaviour
    {
        public static ConveyorCatalog Instance { get; private set; }

        public List<ConveyorType> conveyors = new List<ConveyorType>();
        public List<ProductType> products = new List<ProductType>();

        void Awake()
        {
            Instance = this;
        }

        public int FindConveyor(string nameContains)
        {
            for (int i = 0; i < conveyors.Count; i++)
                if (conveyors[i].displayName.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                    return i;
            return -1;
        }
    }
}
