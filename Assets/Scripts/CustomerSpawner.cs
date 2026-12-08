using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace RopuchNightShift
{
    /// <summary>
    /// Spawns unique customers from Assets/npc_casual_set_00 using a shuffled non-repeating
    /// Shuffle Bag pool so consecutive customers never repeat until every model has visited.
    /// </summary>
    public class CustomerSpawner : MonoBehaviour
    {
        [Header("NPC Prefab Roster (npc_casual_set_00)")]
        [SerializeField] private GameObject[] npcPrefabs;

        [Header("Navigation Waypoints")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform counterStandPoint;
        [SerializeField] private Transform counterLookTarget;
        [SerializeField] private Transform exitPoint;

        [Header("Pacing")]
        [SerializeField] private float initialDelay = 4f;
        [SerializeField] private float minSpawnInterval = 6f;
        [SerializeField] private float maxSpawnInterval = 11f;
        [SerializeField, Range(0f, 1f)] private float baseAnomalyChance = 0.42f;

        public CustomerAI ActiveCustomer { get; private set; }

        private readonly List<GameObject> _shuffleBag = new List<GameObject>();
        private GameObject _lastSpawnedPrefab;
        private float _spawnTimer;
        private int _totalSpawnedCount;

        private void Start()
        {
            RefillShuffleBag();
            _spawnTimer = initialDelay;
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (ActiveCustomer != null) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                SpawnNextCustomer();
            }
        }

        private void RefillShuffleBag()
        {
            _shuffleBag.Clear();
            if (npcPrefabs == null || npcPrefabs.Length == 0) return;

            foreach (GameObject p in npcPrefabs)
            {
                if (p != null) _shuffleBag.Add(p);
            }

            // Fisher-Yates shuffle
            for (int i = _shuffleBag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_shuffleBag[i], _shuffleBag[j]) = (_shuffleBag[j], _shuffleBag[i]);
            }

            // Guarantee no back-to-back repeat across bag refills
            if (_shuffleBag.Count > 1 && _shuffleBag[0] == _lastSpawnedPrefab)
            {
                int swapIdx = Random.Range(1, _shuffleBag.Count);
                (_shuffleBag[0], _shuffleBag[swapIdx]) = (_shuffleBag[swapIdx], _shuffleBag[0]);
            }
        }

        private GameObject DrawUniqueNpcPrefab()
        {
            if (_shuffleBag.Count == 0)
            {
                RefillShuffleBag();
            }
            if (_shuffleBag.Count == 0) return null;

            GameObject picked = _shuffleBag[0];
            _shuffleBag.RemoveAt(0);
            _lastSpawnedPrefab = picked;
            return picked;
        }

        private void SpawnNextCustomer()
        {
            GameObject prefab = DrawUniqueNpcPrefab();
            if (prefab == null || spawnPoint == null || counterStandPoint == null) return;

            _totalSpawnedCount++;

            // First customer is always normal so the player learns the counter loop cleanly
            float progress = GameManager.Instance != null ? GameManager.Instance.ShiftProgress : 0f;
            float anomalyChance = Mathf.Clamp(baseAnomalyChance + progress * 0.18f, 0.25f, 0.68f);
            bool isAnomaly = _totalSpawnedCount > 1 && Random.value < anomalyChance;

            Vector3 spawnPos = spawnPoint.position;
            if (NavMesh.SamplePosition(spawnPos, out NavMeshHit navHit, 4.0f, NavMesh.AllAreas))
            {
                spawnPos = navHit.position;
            }

            GameObject npcObj = Instantiate(prefab, spawnPos, spawnPoint.rotation);
            npcObj.name = $"Customer_{_totalSpawnedCount}_{prefab.name}" + (isAnomaly ? "_Mimic" : "");
            npcObj.transform.localScale = Vector3.one;

            // Ensure Default layer & enabled renderers for full visibility
            foreach (Transform t in npcObj.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 0;
            }
            foreach (Renderer r in npcObj.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
            }

            CustomerAI ai = npcObj.GetComponent<CustomerAI>();
            if (ai == null) ai = npcObj.AddComponent<CustomerAI>();

            Vector3 lookPos = counterLookTarget != null ? counterLookTarget.position : (counterStandPoint.position + Vector3.right * 1.5f);
            Vector3 exitPos = exitPoint != null ? exitPoint.position : spawnPos;
            if (NavMesh.SamplePosition(exitPos, out NavMeshHit exitHit, 4.0f, NavMesh.AllAreas))
            {
                exitPos = exitHit.position;
            }

            ai.Initialize(this, counterStandPoint.position, lookPos, exitPos, isAnomaly);
            ActiveCustomer = ai;
        }

        public void NotifyCustomerLeft(CustomerAI customer)
        {
            if (ActiveCustomer == customer)
            {
                ActiveCustomer = null;
                float progress = GameManager.Instance != null ? GameManager.Instance.ShiftProgress : 0f;
                float speedUp = Mathf.Lerp(1f, 0.7f, progress);
                _spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval) * speedUp;
            }
        }
    }
}
