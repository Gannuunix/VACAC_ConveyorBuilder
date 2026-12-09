using System.Collections.Generic;
using UnityEngine;

namespace VACAC
{
    /// <summary>Global simulation settings and statistics.</summary>
    public class SimulationManager : MonoBehaviour
    {
        public static SimulationManager Instance { get; private set; }

        [Header("Simulation")]
        [Range(0.1f, 5f)] public float speed = 1f;            // metres per second
        [Range(0.3f, 6f)] public float spawnInterval = 1.5f;  // seconds between products
        public bool spawning = true;
        [Tooltip("0 = mixed, 1..n = only that product type")]
        public int productMode = 0;
        [Tooltip("Minimum gap between products on a belt (metres).")]
        public float gap = 0.15f;

        public int Spawned { get; private set; }
        public int Delivered { get; private set; }
        public bool Paused { get; private set; }

        readonly Queue<float> deliveredTimes = new Queue<float>();

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        public int PickProductType()
        {
            var cat = ConveyorCatalog.Instance;
            if (cat == null || cat.products.Count == 0) return -1;
            if (productMode <= 0) return Random.Range(0, cat.products.Count);
            return Mathf.Clamp(productMode - 1, 0, cat.products.Count - 1);
        }

        public void RegisterSpawned() => Spawned++;

        public void RegisterDelivered()
        {
            Delivered++;
            deliveredTimes.Enqueue(Time.time);
        }

        /// <summary>Products that left the end of a line in the last 60 seconds.</summary>
        public int ThroughputPerMinute
        {
            get
            {
                while (deliveredTimes.Count > 0 && Time.time - deliveredTimes.Peek() > 60f)
                    deliveredTimes.Dequeue();
                return deliveredTimes.Count;
            }
        }

        public void ResetStats()
        {
            Spawned = 0;
            Delivered = 0;
            deliveredTimes.Clear();
        }
    }
}
