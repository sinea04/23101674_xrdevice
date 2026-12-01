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
    public float minPunchSpeed = 0.8f;
    public float hitCooldown = 0.15f;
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
    private float currentSpeed;
    private float lastHitTime = -10f;
    private HapticImpulsePlayer hapticPlayer;

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }

        hapticPlayer = GetComponentInParent<HapticImpulsePlayer>();
        previousPosition = transform.position;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (dt > 0f)
        {
            Vector3 instantVelocity = (transform.position - previousPosition) / dt;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, instantVelocity, 0.65f);
            currentSpeed = Mathf.Max(instantVelocity.magnitude, smoothedVelocity.magnitude);
        }
        previousPosition = transform.position;
    }

    private void Update()
    {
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
        float effectiveCooldown = GameManager.Instance != null
            ? GameManager.Instance.GetEffectiveHitCooldown(hitCooldown)
            : hitCooldown;

        if (Time.time - lastHitTime < effectiveCooldown) return;
        if (currentSpeed < minPunchSpeed) return;

        PunchingBag bag = other.GetComponentInParent<PunchingBag>();
        if (bag == null) return;

        PunchType detectedType = ClassifyPunch(smoothedVelocity);
        ExecutePunch(bag, transform.position, detectedType);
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

        PunchingBag bag = FindFirstObjectByType<PunchingBag>();
        if (bag == null) return;

        ExecutePunch(bag, bag.transform.position - Vector3.forward * 0.3f, punchType);
    }

    private void ExecutePunch(PunchingBag bag, Vector3 hitPoint, PunchType punchType)
    {
        lastHitTime = Time.time;

        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            gm.RegisterValidHitForBuffs();
        }

        float comboDmgMult = 1f;
        float comboGoldMult = 1f;
        if (BoxingComboManager.Instance != null)
        {
            BoxingComboManager.Instance.RegisterPunch(punchType, hitPoint, out comboDmgMult, out comboGoldMult);
        }

        double baseDamage = gm != null ? gm.GetPunchDamage() : 10.0;
        double adrMult = gm != null ? gm.GetAdrenalineDamageMultiplier() : 1.0;
        double feverMult = gm != null ? gm.GetFeverDamageMultiplier() : 1.0;

        bool isDoubleImpact = gm != null && gm.RollDoubleImpact();
        int hitCount = isDoubleImpact ? 2 : 1;

        double singleHitDamage = baseDamage * comboDmgMult * adrMult * feverMult;
        for (int i = 0; i < hitCount; i++)
        {
            bag.TakeDamage(singleHitDamage, hitPoint, comboGoldMult);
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
