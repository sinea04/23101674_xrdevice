using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Collider))]
public class VRPunchHand : MonoBehaviour
{
    [Header("Punch Detection")]
    public float minPunchSpeed = 0.35f;
    public float hitCooldown = 0.28f;
    public float punchHitRadius = 0.18f;
    public float exitMargin = 0.14f;
    [Range(0.2f, 0.9f)]
    public float uppercutUpRatio = 0.62f;
    [Range(0.2f, 0.9f)]
    public float hookLateralRatio = 0.58f;

    [Header("Haptic Feedback")]
    [Range(0f, 1f)]
    public float hapticAmplitude = 0.6f;
    public float hapticDuration = 0.1f;

    [Header("Editor Debug (1:잽, 2:훅, 3:어퍼컷, Space:잽)")]
    public bool enableKeyboardDebug = false;

    private Vector3 previousPosition;
    private Vector3 smoothedVelocity;
    private Vector3 peakVelocity;
    private float peakVelocityTime = -10f;
    private float currentSpeed;
    private float lastHitTime = -10f;
    private bool isInsideBag = false;
    private HapticImpulsePlayer hapticPlayer;
    private PunchingBag cachedBag;
    private Collider cachedBagCollider;

    private const float PeakVelocityWindow = 0.12f;

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
            if (col is SphereCollider sphere && sphere.radius < punchHitRadius)
            {
                sphere.radius = punchHitRadius;
            }
        }

        hapticPlayer = GetComponentInParent<HapticImpulsePlayer>();
        previousPosition = transform.position;
    }

    private void Start()
    {
        cachedBag = FindAnyObjectByType<PunchingBag>();
        if (cachedBag != null)
        {
            cachedBagCollider = cachedBag.GetComponentInChildren<Collider>();
        }
    }

    private void Update()
    {
        if (Time.timeSinceLevelLoad < 0.3f)
        {
            previousPosition = transform.position;
            return;
        }

        // Track controller velocity in Update() because TrackedPoseDriver updates poses per render frame
        float dt = Time.deltaTime;
        if (dt > 0.0001f)
        {
            Vector3 instantVelocity = (transform.position - previousPosition) / dt;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, instantVelocity, 0.5f);

            float instSpeed = instantVelocity.magnitude;
            if (Time.time - peakVelocityTime > PeakVelocityWindow || instSpeed >= peakVelocity.magnitude)
            {
                peakVelocity = instantVelocity;
                peakVelocityTime = Time.time;
            }

            currentSpeed = Mathf.Max(instSpeed, smoothedVelocity.magnitude, peakVelocity.magnitude);
        }
        previousPosition = transform.position;

        // Direct frame-accurate proximity check against the punching bag collider for VR controllers
        if (cachedBag != null && cachedBagCollider != null && cachedBagCollider.enabled)
        {
            Vector3 closest = cachedBagCollider.ClosestPoint(transform.position);
            float dist = Vector3.Distance(transform.position, closest);

            if (isInsideBag)
            {
                // Require pulling the hand completely out of the bag (+ small margin against wobble) before allowing next hit
                if (dist > punchHitRadius + exitMargin)
                {
                    isInsideBag = false;
                }
            }
            else if (dist <= punchHitRadius)
            {
                TryExecuteBagHit(cachedBag, closest);
            }
        }

        if (!enableKeyboardDebug) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null) return;
        if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            DebugTestPunch(PunchType.Jab);
        }
        else if (Keyboard.current.digit2Key.wasPressedThisFrame)
        {
            DebugTestPunch(PunchType.Hook);
        }
        else if (Keyboard.current.digit3Key.wasPressedThisFrame)
        {
            DebugTestPunch(PunchType.Uppercut);
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Alpha1))
        {
            DebugTestPunch(PunchType.Jab);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            DebugTestPunch(PunchType.Hook);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            DebugTestPunch(PunchType.Uppercut);
        }
#endif
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHitBag(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<PunchingBag>() != null)
        {
            if (cachedBagCollider == null)
            {
                isInsideBag = false;
            }
            else
            {
                Vector3 closest = cachedBagCollider.ClosestPoint(transform.position);
                if (Vector3.Distance(transform.position, closest) > punchHitRadius + exitMargin)
                {
                    isInsideBag = false;
                }
            }
        }
    }

    private void TryHitBag(Collider other)
    {
        if (isInsideBag) return;

        PunchingBag bag = other.GetComponentInParent<PunchingBag>();
        if (bag == null) return;

        TryExecuteBagHit(bag, transform.position);
    }

    private void TryExecuteBagHit(PunchingBag bag, Vector3 hitPoint)
    {
        if (isInsideBag) return;

        float effectiveCooldown = GameManager.Instance != null
            ? GameManager.Instance.GetEffectiveHitCooldown(hitCooldown)
            : hitCooldown;

        if (Time.time - lastHitTime < effectiveCooldown) return;
        if (currentSpeed < minPunchSpeed) return;

        isInsideBag = true;

        Vector3 velForClassify = peakVelocity.sqrMagnitude > smoothedVelocity.sqrMagnitude
            ? peakVelocity
            : smoothedVelocity;
        PunchType detectedType = ClassifyPunch(velForClassify);
        ExecutePunch(bag, hitPoint, detectedType);
    }

    public PunchType ClassifyPunch(Vector3 velocity)
    {
        float speed = velocity.magnitude;
        if (speed < 0.001f)
        {
            return PunchType.Jab;
        }

        // 1. Uppercut: vertical upward ratio velocity.y / speed >= 0.62f
        if (velocity.y / speed >= uppercutUpRatio)
        {
            return PunchType.Uppercut;
        }

        // 2. Hook: horizontal lateral ratio |Dot(vel.normalized, flatRight)| >= 0.58f
        Transform camTransform = Camera.main != null ? Camera.main.transform : transform.root;
        Vector3 flatForward = Vector3.ProjectOnPlane(camTransform.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
        flatForward.Normalize();
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;

        if (Mathf.Abs(Vector3.Dot(velocity.normalized, flatRight)) >= hookLateralRatio)
        {
            return PunchType.Hook;
        }

        // 3. Jab: forward straight punch
        return PunchType.Jab;
    }

    [ContextMenu("Debug Test Jab")]
    public void DebugTestPunch()
    {
        DebugTestPunch(PunchType.Jab);
    }

    public void DebugTestPunch(PunchType punchType)
    {
        float effectiveCooldown = GameManager.Instance != null
            ? GameManager.Instance.GetEffectiveHitCooldown(hitCooldown)
            : hitCooldown;

        if (Time.time - lastHitTime < effectiveCooldown) return;

        PunchingBag bag = FindAnyObjectByType<PunchingBag>();
        if (bag == null) return;

        ExecutePunch(bag, bag.transform.position - Vector3.forward * 0.3f, punchType);
    }

    private void ExecutePunch(PunchingBag bag, Vector3 hitPoint, PunchType punchType)
    {
        lastHitTime = Time.time;
        // Reset velocity buffers on impact so residual swing velocity cannot trigger a double-hit on bag wobble
        peakVelocity = Vector3.zero;
        smoothedVelocity = Vector3.zero;
        currentSpeed = 0f;

        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            gm.RegisterValidHitForBuffs();
        }

        bool isDoubleImpact = gm != null && gm.RollDoubleImpact();
        int hitCount = isDoubleImpact ? 2 : 1;

        float comboDmgMult = 1f;
        float comboGoldMult = 1f;
        if (BoxingComboManager.Instance != null)
        {
            BoxingComboManager.Instance.RegisterPunch(punchType, hitPoint, out comboDmgMult, out comboGoldMult, isDoubleImpact);
        }

        double baseDamage = gm != null ? gm.GetPunchDamage() : 10.0;
        double adrMult = gm != null ? gm.GetAdrenalineDamageMultiplier() : 1.0;
        double feverMult = gm != null ? gm.GetFeverDamageMultiplier() : 1.0;

        double singleHitDamage = baseDamage * comboDmgMult * adrMult * feverMult;
        for (int i = 0; i < hitCount; i++)
        {
            bag.TakeDamage(singleHitDamage, hitPoint, comboGoldMult, isDoubleImpact && i == 0);
        }

        if (hapticPlayer != null)
        {
            float amp = comboDmgMult > 2f ? 1.0f : hapticAmplitude;
            if (isDoubleImpact)
            {
                StartCoroutine(SendDoubleHapticRoutine(amp, hapticDuration));
            }
            else
            {
                hapticPlayer.SendHapticImpulse(amp, hapticDuration);
            }
        }
    }

    private IEnumerator SendDoubleHapticRoutine(float amplitude, float duration)
    {
        if (hapticPlayer != null) hapticPlayer.SendHapticImpulse(amplitude, duration);
        yield return new WaitForSeconds(0.07f);
        if (hapticPlayer != null) hapticPlayer.SendHapticImpulse(amplitude, duration);
    }
}
