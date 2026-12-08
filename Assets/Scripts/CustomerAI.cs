using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace RopuchNightShift
{
    /// <summary>
    /// Controls an NPC customer navigating via NavMeshAgent, procedural walk/idle animation,
    /// order handling, and the 4 procedural Mimic anomaly tells.
    /// </summary>
    public class CustomerAI : MonoBehaviour, IInteractable
    {
        public enum State
        {
            WalkingToCounter,
            WaitingAtCounter,
            Leaving
        }

        private NavMeshAgent _agent;
        private Animator _animator;
        private CustomerSpawner _spawner;

        private Transform _hipsBone;
        private Transform _spineBone;
        private Transform _neckBone;
        private Transform _headBone;
        private Transform _leftUpperLeg;
        private Transform _rightUpperLeg;
        private Transform _leftLowerLeg;
        private Transform _rightLowerLeg;
        private Transform _leftUpperArm;
        private Transform _rightUpperArm;

        private Vector3 _baseHipsLocalPos;
        private Vector3 _baseNeckLocalPos;
        private Quaternion _baseNeckLocalRot;
        private Quaternion _baseHeadLocalRot;
        private Quaternion _baseLeftLegRot;
        private Quaternion _baseRightLegRot;
        private Quaternion _baseLeftKneeRot;
        private Quaternion _baseRightKneeRot;
        private Quaternion _baseLeftArmRot;
        private Quaternion _baseRightArmRot;
        private Quaternion _baseSpineRot;

        private Vector3 _counterPos;
        private Vector3 _counterLookTarget;
        private Vector3 _exitPos;
        private float _walkCycle;
        private float _patienceTimer;
        private float _twitchTimer;
        private float _twitchBurst;
        private bool _chimePlayed;

        public State CurrentState { get; private set; } = State.WalkingToCounter;
        public bool IsAnomaly { get; private set; }
        public AnomalyType ActiveAnomalies { get; private set; }
        public OrderType RequestedOrder { get; private set; }
        public string OrderDialogue { get; private set; }
        public bool CanInteractAtCounter => CurrentState == State.WaitingAtCounter;

        private readonly List<GameObject> _cctvAuraObjects = new List<GameObject>();

        public void Initialize(CustomerSpawner spawner, Vector3 counterPos, Vector3 counterLookTarget, Vector3 exitPos, bool isAnomaly)
        {
            _spawner = spawner;
            _counterPos = counterPos;
            _counterLookTarget = counterLookTarget;
            _exitPos = exitPos;
            IsAnomaly = isAnomaly;

            SetupComponents();
            CacheBones();
            AssignOrderAndAnomalies();

            _patienceTimer = isAnomaly ? 52f : 48f;
            CurrentState = State.WalkingToCounter;
            if (_agent != null && _agent.isOnNavMesh)
            {
                _agent.SetDestination(_counterPos);
            }
        }

        private void SetupComponents()
        {
            _agent = GetComponent<NavMeshAgent>();
            if (_agent == null) _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = 2.05f;
            _agent.angularSpeed = 320f;
            _agent.acceleration = 10f;
            _agent.stoppingDistance = 0.18f;
            _agent.radius = 0.30f;
            _agent.height = 1.80f;

            CapsuleCollider col = GetComponent<CapsuleCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.9f, 0f);
                col.radius = 0.36f;
                col.height = 1.8f;
            }

            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.enabled = true;
            }
        }

        private void CacheBones()
        {
            if (_animator != null && _animator.avatar != null && _animator.avatar.isHuman)
            {
                _hipsBone = _animator.GetBoneTransform(HumanBodyBones.Hips);
                _spineBone = _animator.GetBoneTransform(HumanBodyBones.Spine);
                _neckBone = _animator.GetBoneTransform(HumanBodyBones.Neck);
                _headBone = _animator.GetBoneTransform(HumanBodyBones.Head);
                _leftUpperLeg = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _rightUpperLeg = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _leftLowerLeg = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _rightLowerLeg = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }

            // Fallback name lookup if needed
            _hipsBone ??= FindBone("Hips");
            _spineBone ??= FindBone("Spine");
            _neckBone ??= FindBone("Neck");
            _headBone ??= FindBone("Head");
            _leftUpperLeg ??= FindBone("LeftUpLeg");
            _rightUpperLeg ??= FindBone("RightUpLeg");
            _leftLowerLeg ??= FindBone("LeftLeg");
            _rightLowerLeg ??= FindBone("RightLeg");
            _leftUpperArm ??= FindBone("LeftArm");
            _rightUpperArm ??= FindBone("RightArm");

            if (_hipsBone != null) _baseHipsLocalPos = _hipsBone.localPosition;
            if (_spineBone != null) _baseSpineRot = _spineBone.localRotation;
            if (_neckBone != null)
            {
                _baseNeckLocalPos = _neckBone.localPosition;
                _baseNeckLocalRot = _neckBone.localRotation;
            }
            if (_headBone != null) _baseHeadLocalRot = _headBone.localRotation;
            if (_leftUpperLeg != null) _baseLeftLegRot = _leftUpperLeg.localRotation;
            if (_rightUpperLeg != null) _baseRightLegRot = _rightUpperLeg.localRotation;
            if (_leftLowerLeg != null) _baseLeftKneeRot = _leftLowerLeg.localRotation;
            if (_rightLowerLeg != null) _baseRightKneeRot = _rightLowerLeg.localRotation;
            if (_leftUpperArm != null) _baseLeftArmRot = _leftUpperArm.localRotation;
            if (_rightUpperArm != null) _baseRightArmRot = _rightUpperArm.localRotation;
        }

        private Transform FindBone(string exactName)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName) return t;
            }
            return null;
        }

        private void AssignOrderAndAnomalies()
        {
            if (!IsAnomaly)
            {
                ActiveAnomalies = AnomalyType.None;
                OrderType[] normalOrders = { OrderType.Fries, OrderType.HotDog, OrderType.Soda };
                RequestedOrder = normalOrders[Random.Range(0, normalOrders.Length)];
                OrderDialogue = BuildNormalDialogue(RequestedOrder);
                return;
            }

            // Pick 2 or 3 distinct anomaly tells so the player always has inspectable clues
            AnomalyType[] pool =
            {
                AnomalyType.NeckBoneDistortion,
                AnomalyType.UncannyMaterialOrShadow,
                AnomalyType.DialogueGlitchOrForbidden,
                AnomalyType.CctvDistortion
            };

            // Shuffle pool
            for (int i = pool.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int tellCount = Random.Range(2, 4);
            ActiveAnomalies = AnomalyType.None;
            for (int i = 0; i < tellCount; i++)
            {
                ActiveAnomalies |= pool[i];
            }

            // Ensure CCTV anomaly or Neck/Material tell is present if Dialogue isn't chosen
            if ((ActiveAnomalies & AnomalyType.DialogueGlitchOrForbidden) != 0 && Random.value < 0.55f)
            {
                RequestedOrder = OrderType.TaintedMeat;
            }
            else
            {
                OrderType[] foodOrders = { OrderType.Fries, OrderType.HotDog, OrderType.Soda };
                RequestedOrder = foodOrders[Random.Range(0, foodOrders.Length)];
            }

            OrderDialogue = (ActiveAnomalies & AnomalyType.DialogueGlitchOrForbidden) != 0
                ? BuildAnomalousDialogue(RequestedOrder)
                : BuildNormalDialogue(RequestedOrder);

            if ((ActiveAnomalies & AnomalyType.UncannyMaterialOrShadow) != 0)
            {
                ApplyUncannyMaterialAndShadow();
            }

            if ((ActiveAnomalies & AnomalyType.CctvDistortion) != 0)
            {
                BuildCctvAnomalyAura();
            }
        }

        private void ApplyUncannyMaterialAndShadow()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            Color sicklyTint = new Color(0.68f, 0.84f, 0.66f);

            foreach (Renderer r in renderers)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                foreach (Material m in r.materials)
                {
                    if (m == null) continue;
                    if (m.HasProperty("_BaseColor"))
                    {
                        m.SetColor("_BaseColor", m.GetColor("_BaseColor") * sicklyTint);
                    }
                    else if (m.HasProperty("_Color"))
                    {
                        m.SetColor("_Color", m.GetColor("_Color") * sicklyTint);
                    }
                    if (m.HasProperty("_Smoothness"))
                    {
                        m.SetFloat("_Smoothness", Mathf.Max(m.GetFloat("_Smoothness"), 0.72f));
                    }
                }
            }
        }

        private void BuildCctvAnomalyAura()
        {
            int cctvLayer = LayerMask.NameToLayer("CCTVOnly");
            if (cctvLayer < 0) cctvLayer = 0; // Fallback if layer not yet created

            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");

            // Creepy tall dark silhouette + glowing white/crimson eyes visible only on CCTV
            GameObject aura = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            aura.name = "CCTV_DistortionAura";
            Destroy(aura.GetComponent<Collider>());
            aura.transform.SetParent(transform, false);
            aura.transform.localPosition = new Vector3(0f, 1.05f, -0.08f);
            aura.transform.localScale = new Vector3(0.75f, 1.08f, 0.75f);
            aura.layer = cctvLayer;
            Renderer ar = aura.GetComponent<Renderer>();
            if (ar != null && urpUnlit != null)
            {
                ar.material = new Material(urpUnlit);
                ar.material.color = new Color(0.03f, 0.0f, 0.02f, 1f);
            }
            _cctvAuraObjects.Add(aura);

            // Two bright anomalous eyes visible through CCTV
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = "CCTV_GlitchEye";
                Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(transform, false);
                eye.transform.localPosition = new Vector3(side * 0.08f, 1.68f, 0.16f);
                eye.transform.localScale = Vector3.one * 0.065f;
                eye.layer = cctvLayer;
                Renderer er = eye.GetComponent<Renderer>();
                if (er != null && urpUnlit != null)
                {
                    er.material = new Material(urpUnlit);
                    er.material.color = new Color(1f, 0.15f, 0.15f, 1f);
                }
                _cctvAuraObjects.Add(eye);
            }
        }

        private string BuildNormalDialogue(OrderType order)
        {
            switch (order)
            {
                case OrderType.Fries:
                    string[] friesLines =
                    {
                        "Dobry wieczór. Poproszę porcję gorących frytek.",
                        "Późno już... Wrzucisz mi frytki? Strasznie tu cicho.",
                        "Cześć, poproszę frytki na wynos."
                    };
                    return friesLines[Random.Range(0, friesLines.Length)];
                case OrderType.HotDog:
                    string[] dogLines =
                    {
                        "Zimno na tej drodze... Poproszę jednego hot-doga.",
                        "Dobry. Zrobisz mi hot-doga z grilla?",
                        "Głodny jestem po trasie. Poproszę hot-doga."
                    };
                    return dogLines[Random.Range(0, dogLines.Length)];
                default:
                    string[] sodaLines =
                    {
                        "Poproszę tylko zimny napój z lodówki, śpieszę się.",
                        "Hej, daj mi jeden gazowany napój.",
                        "Zimny napój poproszę. Dzięki."
                    };
                    return sodaLines[Random.Range(0, sodaLines.Length)];
            }
        }

        private string BuildAnomalousDialogue(OrderType order)
        {
            if (order == OrderType.TaintedMeat)
            {
                string[] forbiddenLines =
                {
                    "P-poproszę... to surowe, zepsute mięso z dna ciemnej chłodni...",
                    "Nie chcę frytek. Przynieś mi surowe, gnijące mięso z zaplecza. Ono lubi zapach krwi.",
                    "Daj mi... surowe zepsute mięso z chłodni... szyb#o, bo zgasną światła."
                };
                return forbiddenLines[Random.Range(0, forbiddenLines.Length)];
            }

            string[] glitchedLines =
            {
                $"P-p-poproszę {ItemHelper.GetOrderPolishName(order)}... a ty... masz taką ładną skórę...",
                $"Daj mi {ItemHelper.GetOrderPolishName(order)}. Czemu tak patrzysz na moją szyję?",
                $"Ch-chcę {ItemHelper.GetOrderPolishName(order)}... Ktoś stoi za tobą na zapleczu."
            };
            return glitchedLines[Random.Range(0, glitchedLines.Length)];
        }

        private static readonly int AnimSpeedHash = Animator.StringToHash("Speed");

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                if (_agent != null && _agent.isOnNavMesh) _agent.isStopped = true;
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    _animator.SetFloat(AnimSpeedHash, 0f);
                }
                return;
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                float currentSpeed = (_agent != null && _agent.enabled) ? _agent.velocity.magnitude : 0f;
                _animator.SetFloat(AnimSpeedHash, currentSpeed);
            }

            if (CurrentState == State.WalkingToCounter)
            {
                if (!_chimePlayed && Vector3.Distance(transform.position, _counterPos) < 4.5f)
                {
                    _chimePlayed = true;
                    ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.DoorChimeClip, 0.55f);
                }

                if (_agent != null && !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + 0.08f)
                {
                    CurrentState = State.WaitingAtCounter;
                    _agent.isStopped = true;
                    UIManager.Instance?.ShowCustomerDialogue(
                        "Klient przy ladzie",
                        OrderDialogue,
                        (ActiveAnomalies & AnomalyType.DialogueGlitchOrForbidden) != 0);
                }
            }
            else if (CurrentState == State.WaitingAtCounter)
            {
                // Face the player counter smoothly
                Vector3 lookDir = _counterLookTarget - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 5f);
                }

                _patienceTimer -= Time.deltaTime;
                if (_patienceTimer <= 0f)
                {
                    OnPatienceExpired();
                }
            }
            else if (CurrentState == State.Leaving)
            {
                if (_agent != null && !_agent.pathPending && _agent.remainingDistance <= 0.6f)
                {
                    _spawner?.NotifyCustomerLeft(this);
                    Destroy(gameObject);
                }
            }

            // Animate CCTV glitch aura flicker
            if (_cctvAuraObjects.Count > 0)
            {
                bool showPulse = Mathf.Sin(Time.time * 18f) > -0.65f;
                foreach (var obj in _cctvAuraObjects)
                {
                    if (obj != null) obj.SetActive(showPulse);
                }
            }
        }

        private void LateUpdate()
        {
            // Only use procedural bone fallback if no Humanoid AnimatorController is assigned
            if (_animator == null || _animator.runtimeAnimatorController == null)
            {
                ApplyProceduralWalkAndIdle();
            }
            ApplyNeckDistortionAnomaly();
        }

        private void ApplyProceduralWalkAndIdle()
        {
            float speed = _agent != null ? _agent.velocity.magnitude : 0f;
            bool moving = speed > 0.08f;

            if (moving)
            {
                _walkCycle += Time.deltaTime * speed * 4.4f;
                float swing = Mathf.Sin(_walkCycle) * 26f;
                float kneeL = Mathf.Max(0f, -Mathf.Sin(_walkCycle)) * 28f;
                float kneeR = Mathf.Max(0f, Mathf.Sin(_walkCycle)) * 28f;
                float bob = Mathf.Abs(Mathf.Cos(_walkCycle)) * 0.035f;

                if (_hipsBone != null) _hipsBone.localPosition = _baseHipsLocalPos + new Vector3(0f, bob, 0f);
                if (_leftUpperLeg != null) _leftUpperLeg.localRotation = _baseLeftLegRot * Quaternion.Euler(swing, 0f, 0f);
                if (_rightUpperLeg != null) _rightUpperLeg.localRotation = _baseRightLegRot * Quaternion.Euler(-swing, 0f, 0f);
                if (_leftLowerLeg != null) _leftLowerLeg.localRotation = _baseLeftKneeRot * Quaternion.Euler(kneeL, 0f, 0f);
                if (_rightLowerLeg != null) _rightLowerLeg.localRotation = _baseRightKneeRot * Quaternion.Euler(kneeR, 0f, 0f);
                if (_leftUpperArm != null) _leftUpperArm.localRotation = _baseLeftArmRot * Quaternion.Euler(-swing * 0.55f, 0f, 0f);
                if (_rightUpperArm != null) _rightUpperArm.localRotation = _baseRightArmRot * Quaternion.Euler(swing * 0.55f, 0f, 0f);
                if (_spineBone != null) _spineBone.localRotation = _baseSpineRot * Quaternion.Euler(3f, Mathf.Sin(_walkCycle) * 2.5f, 0f);
            }
            else
            {
                float breath = Mathf.Sin(Time.time * 2.1f);
                if (_hipsBone != null) _hipsBone.localPosition = _baseHipsLocalPos;
                if (_leftUpperLeg != null) _leftUpperLeg.localRotation = _baseLeftLegRot;
                if (_rightUpperLeg != null) _rightUpperLeg.localRotation = _baseRightLegRot;
                if (_leftLowerLeg != null) _leftLowerLeg.localRotation = _baseLeftKneeRot;
                if (_rightLowerLeg != null) _rightLowerLeg.localRotation = _baseRightKneeRot;
                if (_leftUpperArm != null) _leftUpperArm.localRotation = _baseLeftArmRot;
                if (_rightUpperArm != null) _rightUpperArm.localRotation = _baseRightArmRot;
                if (_spineBone != null) _spineBone.localRotation = _baseSpineRot * Quaternion.Euler(breath * 1.4f, 0f, 0f);
            }
        }

        private void ApplyNeckDistortionAnomaly()
        {
            if (!IsAnomaly || (ActiveAnomalies & AnomalyType.NeckBoneDistortion) == 0) return;

            bool playerLookingAway = false;
            if (Camera.main != null)
            {
                Vector3 toNpc = (transform.position + Vector3.up * 1.5f - Camera.main.transform.position).normalized;
                float dot = Vector3.Dot(Camera.main.transform.forward, toNpc);
                playerLookingAway = dot < 0.72f;
            }

            _twitchTimer -= Time.deltaTime;
            if (_twitchTimer <= 0f)
            {
                _twitchTimer = Random.Range(0.25f, playerLookingAway ? 0.5f : 1.4f);
                _twitchBurst = Random.Range(0.08f, 0.2f);
            }

            float twitchAngle = 0f;
            if (_twitchBurst > 0f)
            {
                _twitchBurst -= Time.deltaTime;
                twitchAngle = Mathf.Sin(Time.time * 55f) * (playerLookingAway ? 26f : 14f);
            }

            bool hasController = _animator != null && _animator.runtimeAnimatorController != null;
            if (_neckBone != null)
            {
                if (!hasController) _neckBone.localPosition = _baseNeckLocalPos + new Vector3(0f, 0.055f, 0.01f);
                Quaternion baseNeck = hasController ? _neckBone.localRotation : _baseNeckLocalRot;
                _neckBone.localRotation = baseNeck * Quaternion.Euler(14f, 0f, 26f + twitchAngle * 0.5f);
            }
            if (_headBone != null)
            {
                Quaternion baseHead = hasController ? _headBone.localRotation : _baseHeadLocalRot;
                _headBone.localRotation = baseHead * Quaternion.Euler(-8f, twitchAngle * 0.4f, 16f);
            }
        }

        public string GetPrompt(PlayerInteraction player)
        {
            if (CurrentState != State.WaitingAtCounter)
            {
                return "Klient w drodze...";
            }

            if (player.HeldItem == CarriedItemType.None)
            {
                return $"Zamówienie: {ItemHelper.GetOrderPolishName(RequestedOrder)} (przynieś produkt)";
            }

            return $"[E] Podaj: {ItemHelper.GetPolishName(player.HeldItem)}";
        }

        public void Interact(PlayerInteraction player)
        {
            if (CurrentState != State.WaitingAtCounter) return;

            if (player.HeldItem == CarriedItemType.None)
            {
                UIManager.Instance?.ShowCustomerDialogue(
                    "Klient przy ladzie",
                    OrderDialogue,
                    (ActiveAnomalies & AnomalyType.DialogueGlitchOrForbidden) != 0);
                return;
            }

            ServeItem(player);
        }

        public void ServeItem(PlayerInteraction player)
        {
            CarriedItemType item = player.HeldItem;
            player.ClearHeldItem();

            if (IsAnomaly)
            {
                // Serving a Mimic feeds the Entity!
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.CrunchHorrorClip, 0.85f);
                GameManager.Instance?.RecordMistake();
                GameManager.Instance?.AddThreat(35f, "Coś chrupnęło w ciemności... To nie był człowiek!");
                UIManager.Instance?.ShowCustomerDialogue("???", "Dziękuję... Pyszne... Do zobaczenia wkrótce.", true);
                BeginLeaving();
                return;
            }

            // Normal human customer
            if (ItemHelper.DoesItemSatisfyOrder(item, RequestedOrder))
            {
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.CashRegisterClip, 0.7f);
                GameManager.Instance?.RecordCustomerServed();
                GameManager.Instance?.ReduceFired(15f);
                UIManager.Instance?.ShowToast("Klient obsłużony prawidłowo (-15% niezadowolenia szefa).", 2.5f);
                BeginLeaving();
            }
            else
            {
                GameManager.Instance?.RecordMistake();
                GameManager.Instance?.AddFired(10f, "Wydano złe zamówienie klientowi!");
                UIManager.Instance?.ShowToast($"To nie to! Klient zamawiał: {ItemHelper.GetOrderPolishName(RequestedOrder)}.", 3f);
                BeginLeaving();
            }
        }

        public void RefuseService()
        {
            if (CurrentState != State.WaitingAtCounter) return;

            if (IsAnomaly)
            {
                ProceduralAudioBank.Instance?.PlayOneShot(ProceduralAudioBank.Instance.RepelHissClip, 0.75f);
                GameManager.Instance?.RecordAnomalyRejected();
                GameManager.Instance?.ReduceThreat(5f);
                UIManager.Instance?.ShowToast("Rozpoznano anomalię! Istota wycofuje się w las.", 3f);
            }
            else
            {
                GameManager.Instance?.RecordMistake();
                GameManager.Instance?.AddFired(25f, "Odmówiono obsługi zwykłemu klientowi!");
            }

            BeginLeaving();
        }

        private void OnPatienceExpired()
        {
            if (IsAnomaly)
            {
                GameManager.Instance?.AddThreat(12f, "Dziwny gość zniknął w mroku... Czujesz jego wzrok.");
            }
            else
            {
                GameManager.Instance?.AddFired(18f, "Klient wyszedł wściekły bez obsługi!");
            }
            BeginLeaving();
        }

        private void BeginLeaving()
        {
            CurrentState = State.Leaving;
            UIManager.Instance?.HideCustomerDialogue();
            if (_agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                _agent.speed = IsAnomaly ? 2.65f : 2.1f;
                _agent.SetDestination(_exitPos);
            }
            else
            {
                _spawner?.NotifyCustomerLeft(this);
                Destroy(gameObject);
            }
        }
    }
}
