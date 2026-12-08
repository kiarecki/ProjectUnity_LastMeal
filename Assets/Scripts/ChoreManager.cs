using System.Collections.Generic;
using UnityEngine;

namespace RopuchNightShift
{
    /// <summary>
    /// Periodically activates store chores (floor spills, shelf restocking, overflowing trash)
    /// and applies gradual FiredMeter pressure if chores pile up unattended.
    /// </summary>
    public class ChoreManager : MonoBehaviour
    {
        public static ChoreManager Instance { get; private set; }

        [Header("Chore Targets")]
        [SerializeField] private SpillSpot[] spillSpots;
        [SerializeField] private RestockShelf[] restockShelves;
        [SerializeField] private TrashBinStation trashBin;

        [Header("Timing & Pressure")]
        [SerializeField] private float choreSpawnInterval = 28f;
        [SerializeField] private float firedPerSecondPerChore = 0.55f;

        private float _nextChoreTimer = 14f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            // Activate one initial spill and one empty shelf so the store feels lived-in right away
            ActivateRandomSpill();
            ActivateRandomShelf();
            RefreshChoreHud();
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            _nextChoreTimer -= Time.deltaTime;
            if (_nextChoreTimer <= 0f)
            {
                _nextChoreTimer = choreSpawnInterval;
                TriggerRandomChore();
            }

            int activeCount = CountActiveChores(out string hint);
            if (activeCount > 0 && GameManager.Instance != null)
            {
                // Allow a soft 1-chore buffer; multiple neglected chores steadily upset the boss
                float penaltyMultiplier = activeCount >= 2 ? activeCount : 0.35f;
                GameManager.Instance.AddFired(firedPerSecondPerChore * penaltyMultiplier * Time.deltaTime);
            }
            UIManager.Instance?.UpdateChoresStatus(activeCount, hint);
        }

        private void TriggerRandomChore()
        {
            float roll = Random.value;
            if (roll < 0.42f)
            {
                if (!ActivateRandomSpill()) ActivateRandomShelf();
            }
            else if (roll < 0.82f)
            {
                if (!ActivateRandomShelf()) ActivateRandomSpill();
            }
            else if (trashBin != null && !trashBin.NeedsEmptying)
            {
                trashBin.SetNeedsEmptying(true);
                UIManager.Instance?.ShowToast("Kosz na śmieci jest pełny! Wynieś worek do kontenera za sklepem.", 3.5f);
            }
            RefreshChoreHud();
        }

        private bool ActivateRandomSpill()
        {
            if (spillSpots == null || spillSpots.Length == 0) return false;
            List<SpillSpot> inactive = new List<SpillSpot>();
            foreach (var s in spillSpots)
            {
                if (s != null && !s.IsDirty) inactive.Add(s);
            }
            if (inactive.Count == 0) return false;

            SpillSpot chosen = inactive[Random.Range(0, inactive.Count)];
            chosen.SetDirty(true);
            return true;
        }

        private bool ActivateRandomShelf()
        {
            if (restockShelves == null || restockShelves.Length == 0) return false;
            List<RestockShelf> full = new List<RestockShelf>();
            foreach (var sh in restockShelves)
            {
                if (sh != null && !sh.NeedsRestock) full.Add(sh);
            }
            if (full.Count == 0) return false;

            RestockShelf chosen = full[Random.Range(0, full.Count)];
            chosen.SetNeedsRestock(true);
            return true;
        }

        public int CountActiveChores(out string hint)
        {
            int count = 0;
            hint = "";

            if (spillSpots != null)
            {
                foreach (var s in spillSpots)
                {
                    if (s != null && s.IsDirty)
                    {
                        count++;
                        if (string.IsNullOrEmpty(hint)) hint = "Wytrzyj plamę mopem";
                    }
                }
            }

            if (restockShelves != null)
            {
                foreach (var sh in restockShelves)
                {
                    if (sh != null && sh.NeedsRestock)
                    {
                        count++;
                        if (string.IsNullOrEmpty(hint)) hint = "Uzupełnij pustą półkę z zaplecza";
                    }
                }
            }

            if (trashBin != null && trashBin.NeedsEmptying)
            {
                count++;
                if (string.IsNullOrEmpty(hint)) hint = "Wynieś śmieci do kontenera";
            }

            return count;
        }

        public void RefreshChoreHud()
        {
            int count = CountActiveChores(out string hint);
            UIManager.Instance?.UpdateChoresStatus(count, hint);
        }
    }
}
