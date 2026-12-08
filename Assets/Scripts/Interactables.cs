using TMPro;
using UnityEngine;

namespace RopuchNightShift
{
    /// <summary>
    /// Simple pickup / dispenser station for raw fries, raw hot-dogs, cold sodas,
    /// mop, backroom supply boxes, and the tainted raw meat in the dark freezer.
    /// </summary>
    public class ItemPickupStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private CarriedItemType itemToGive = CarriedItemType.Soda;
        [SerializeField] private string actionVerb = "Weź";
        [SerializeField] private bool isTaintedFreezer = false;

        public string GetPrompt(PlayerInteraction player)
        {
            if (player.HeldItem == CarriedItemType.Mop && itemToGive == CarriedItemType.Mop)
            {
                return "[E] Odłóż mop";
            }
            return $"[E] {actionVerb}: {ItemHelper.GetPolishName(itemToGive)}";
        }

        public void Interact(PlayerInteraction player)
        {
            if (itemToGive == CarriedItemType.Mop && player.HeldItem == CarriedItemType.Mop)
            {
                player.ClearHeldItem();
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.ClickClip, 0.45f);
                return;
            }

            if (player.TryPickUpItem(itemToGive) && isTaintedFreezer)
            {
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.BreathingClip, 0.5f);
                GameManager.Instance?.TriggerHorrorBurst(1.2f);
                UIManager.Instance?.ShowToast("Zimne, oślizgłe mięso z dna chłodni... Po co komu coś takiego?", 3f);
            }
        }
    }

    /// <summary>
    /// Interactive Deep Fryer or Roller Grill: place raw food, wait 8s to cook, retrieve before 18s burn!
    /// </summary>
    public class CookingStation : MonoBehaviour, IInteractable
    {
        public enum ApplianceType { Fryer, RollerGrill }

        [SerializeField] private ApplianceType appliance = ApplianceType.Fryer;
        [SerializeField] private float cookDuration = 8f;
        [SerializeField] private float burnTime = 18f;
        [SerializeField] private TextMeshPro statusLabel;
        [SerializeField] private Light statusLight;
        [SerializeField] private AudioSource loopAudio;

        private enum CookState { Empty, Cooking, Ready, Burnt }
        private CookState _state = CookState.Empty;
        private float _timer;

        private CarriedItemType ExpectedRaw => appliance == ApplianceType.Fryer ? CarriedItemType.RawFries : CarriedItemType.RawHotDog;
        private CarriedItemType ReadyItem => appliance == ApplianceType.Fryer ? CarriedItemType.CookedFries : CarriedItemType.CookedHotDog;
        private CarriedItemType BurntItem => appliance == ApplianceType.Fryer ? CarriedItemType.BurntFries : CarriedItemType.BurntHotDog;
        private string ApplianceName => appliance == ApplianceType.Fryer ? "Frytkownica" : "Grill rolkowy";

        private void Start()
        {
            RefreshDiegeticCue();
        }

        private void Update()
        {
            if (_state == CookState.Cooking)
            {
                _timer += Time.deltaTime;
                if (_timer >= cookDuration)
                {
                    _state = CookState.Ready;
                    _timer = 0f;
                    ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.AlertBeepClip, 0.55f);
                }
                RefreshDiegeticCue();
            }
            else if (_state == CookState.Ready)
            {
                _timer += Time.deltaTime;
                if (_timer >= burnTime)
                {
                    _state = CookState.Burnt;
                    UIManager.Instance?.ShowToast($"{ApplianceName}: Jedzenie się spaliło! Wyrzuć je do kosza.", 3f);
                }
                RefreshDiegeticCue();
            }
        }

        public string GetPrompt(PlayerInteraction player)
        {
            switch (_state)
            {
                case CookState.Empty:
                    if (player.HeldItem == ExpectedRaw)
                        return $"[E] Usmaż ({ItemHelper.GetPolishName(ExpectedRaw)})";
                    return $"{ApplianceName} (wolna — weź najpierw {ItemHelper.GetPolishName(ExpectedRaw)})";
                case CookState.Cooking:
                    int left = Mathf.CeilToInt(cookDuration - _timer);
                    return $"{ApplianceName}: Smażenie... ({left}s)";
                case CookState.Ready:
                    return $"[E] Wyjmij: {ItemHelper.GetPolishName(ReadyItem)}";
                case CookState.Burnt:
                    return $"[E] Wyjmij spalone jedzenie ({ItemHelper.GetPolishName(BurntItem)})";
                default:
                    return ApplianceName;
            }
        }

        public void Interact(PlayerInteraction player)
        {
            if (_state == CookState.Empty)
            {
                if (player.HeldItem == ExpectedRaw)
                {
                    player.ClearHeldItem();
                    _state = CookState.Cooking;
                    _timer = 0f;
                    if (loopAudio != null && ProceduralAudioBank.Instance != null)
                    {
                        loopAudio.clip = ProceduralAudioBank.Instance.SizzleClip;
                        loopAudio.loop = true;
                        loopAudio.Play();
                    }
                    RefreshDiegeticCue();
                }
                else
                {
                    UIManager.Instance?.ShowToast($"Potrzebujesz: {ItemHelper.GetPolishName(ExpectedRaw)}.", 2.2f);
                }
            }
            else if (_state == CookState.Ready)
            {
                if (player.TryPickUpItem(ReadyItem))
                {
                    _state = CookState.Empty;
                    if (loopAudio != null) loopAudio.Stop();
                    RefreshDiegeticCue();
                }
            }
            else if (_state == CookState.Burnt)
            {
                if (player.TryPickUpItem(BurntItem))
                {
                    _state = CookState.Empty;
                    if (loopAudio != null) loopAudio.Stop();
                    RefreshDiegeticCue();
                }
            }
        }

        private void RefreshDiegeticCue()
        {
            if (statusLabel != null)
            {
                switch (_state)
                {
                    case CookState.Empty: statusLabel.text = "GOTOWA"; break;
                    case CookState.Cooking: statusLabel.text = $"{Mathf.CeilToInt(cookDuration - _timer)}s"; break;
                    case CookState.Ready: statusLabel.text = "ODBIERZ!"; break;
                    case CookState.Burnt: statusLabel.text = "SPALONE!"; break;
                }
            }
            if (statusLight != null)
            {
                switch (_state)
                {
                    case CookState.Empty: statusLight.color = new Color(0.4f, 0.7f, 0.9f); break;
                    case CookState.Cooking: statusLight.color = new Color(1f, 0.6f, 0.1f); break;
                    case CookState.Ready: statusLight.color = new Color(0.2f, 1f, 0.35f); break;
                    case CookState.Burnt: statusLight.color = new Color(1f, 0.15f, 0.15f); break;
                }
            }
        }
    }

    /// <summary>
    /// Store floor spill that appears during the shift and must be cleaned with the Mop.
    /// </summary>
    public class SpillSpot : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private Collider interactCollider;

        public bool IsDirty { get; private set; }

        public void SetDirty(bool dirty)
        {
            IsDirty = dirty;
            if (visualRoot != null) visualRoot.SetActive(dirty);
            if (interactCollider != null) interactCollider.enabled = dirty;
        }

        public string GetPrompt(PlayerInteraction player)
        {
            return player.HeldItem == CarriedItemType.Mop
                ? "[E] Wytrzyj plamę mopem"
                : "Brudna plama (weź Mop z kąta)";
        }

        public void Interact(PlayerInteraction player)
        {
            if (!IsDirty) return;
            if (player.HeldItem != CarriedItemType.Mop)
            {
                UIManager.Instance?.ShowToast("Weź najpierw Mop z rogu kuchni!", 2.2f);
                return;
            }

            ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.MopClip, 0.65f);
            SetDirty(false);
            GameManager.Instance?.RecordChoreCompleted();
            GameManager.Instance?.ReduceFired(6f);
            ChoreManager.Instance?.RefreshChoreHud();
            UIManager.Instance?.ShowToast("Plama starta!", 2f);
        }
    }

    /// <summary>
    /// Store shelf that occasionally needs restocking with a SupplyBox from the backroom.
    /// </summary>
    public class RestockShelf : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameObject emptyIndicator;
        [SerializeField] private GameObject stockedProps;

        public bool NeedsRestock { get; private set; }

        public void SetNeedsRestock(bool needs)
        {
            NeedsRestock = needs;
            if (emptyIndicator != null) emptyIndicator.SetActive(needs);
            if (stockedProps != null) stockedProps.SetActive(!needs);
        }

        public string GetPrompt(PlayerInteraction player)
        {
            if (!NeedsRestock) return "Półka jest uzupełniona";
            return player.HeldItem == CarriedItemType.SupplyBox
                ? "[E] Uzupełnij półkę towarem"
                : "Pusta półka (przynieś Karton z zaplecza)";
        }

        public void Interact(PlayerInteraction player)
        {
            if (!NeedsRestock) return;
            if (player.HeldItem != CarriedItemType.SupplyBox)
            {
                UIManager.Instance?.ShowToast("Przynieś Karton z towarem z półki na zapleczu!", 2.5f);
                return;
            }

            player.ClearHeldItem();
            SetNeedsRestock(false);
            GameManager.Instance?.RecordChoreCompleted();
            GameManager.Instance?.ReduceFired(8f);
            ChoreManager.Instance?.RefreshChoreHud();
            UIManager.Instance?.ShowToast("Półka uzupełniona!", 2f);
        }
    }

    /// <summary>
    /// Kitchen trash bin: lets player discard unwanted/burnt items or carry out a full TrashBag.
    /// </summary>
    public class TrashBinStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameObject fullBagVisual;

        public bool NeedsEmptying { get; private set; }

        public void SetNeedsEmptying(bool full)
        {
            NeedsEmptying = full;
            if (fullBagVisual != null) fullBagVisual.SetActive(full);
        }

        public string GetPrompt(PlayerInteraction player)
        {
            if (player.HeldItem != CarriedItemType.None && player.HeldItem != CarriedItemType.TrashBag)
            {
                return $"[E] Wyrzuć do kosza ({ItemHelper.GetPolishName(player.HeldItem)})";
            }
            if (NeedsEmptying)
            {
                return "[E] Wyjmij pełny worek ze śmieciami";
            }
            return "Kosz na śmieci (pusty)";
        }

        public void Interact(PlayerInteraction player)
        {
            if (player.HeldItem != CarriedItemType.None && player.HeldItem != CarriedItemType.TrashBag)
            {
                player.ClearHeldItem();
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.ClickClip, 0.45f);
                UIManager.Instance?.ShowToast("Wyrzucono do kosza.", 1.6f);
                return;
            }

            if (NeedsEmptying && player.TryPickUpItem(CarriedItemType.TrashBag))
            {
                SetNeedsEmptying(false);
                ChoreManager.Instance?.RefreshChoreHud();
                UIManager.Instance?.ShowToast("Wynieś worek do kontenera za sklepem!", 2.8f);
            }
        }
    }

    /// <summary>
    /// Exterior dumpster behind the store for disposing TrashBag.
    /// </summary>
    public class DumpsterStation : MonoBehaviour, IInteractable
    {
        public string GetPrompt(PlayerInteraction player)
        {
            return player.HeldItem == CarriedItemType.TrashBag
                ? "[E] Wrzuć worek ze śmieciami do kontenera"
                : "Kontener na śmieci";
        }

        public void Interact(PlayerInteraction player)
        {
            if (player.HeldItem != CarriedItemType.TrashBag) return;
            player.ClearHeldItem();
            ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.ClickClip, 0.6f);
            GameManager.Instance?.RecordChoreCompleted();
            GameManager.Instance?.ReduceFired(8f);
            UIManager.Instance?.ShowToast("Śmieci wyniesione.", 2f);
        }
    }

    /// <summary>
    /// Counter button/sign letting the player refuse service to the current customer at the counter via [E].
    /// </summary>
    public class RefuseBellInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private CustomerSpawner spawner;

        public string GetPrompt(PlayerInteraction player)
        {
            if (spawner != null && spawner.ActiveCustomer != null && spawner.ActiveCustomer.CanInteractAtCounter)
            {
                return "[E] Odmów obsługi klientowi";
            }
            return "Przycisk odmowy obsługi (brak klienta)";
        }

        public void Interact(PlayerInteraction player)
        {
            if (spawner != null && spawner.ActiveCustomer != null && spawner.ActiveCustomer.CanInteractAtCounter)
            {
                spawner.ActiveCustomer.RefuseService();
            }
        }
    }

    /// <summary>
    /// Trigger volume inside the dark backroom/freezer to escalate heartbeat & fog tension.
    /// </summary>
    public class BackroomTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<FirstPersonController>() != null)
            {
                GameManager.Instance?.SetInBackroom(true);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponent<FirstPersonController>() != null)
            {
                GameManager.Instance?.SetInBackroom(false);
            }
        }
    }
}
