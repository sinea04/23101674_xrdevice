using System;
using UnityEngine;
using UnityEngine.UI;

public class PunchingBag : MonoBehaviour
{
    [Header("HP UI References")]
    public Transform hpCanvasTransform;
    public Text stageNameText;
    public Slider hpSlider;
    public Text hpText;
    public bool billboardToCamera = true;

    [Header("Buff HUD References")]
    public Text adrenalineText;
    public Slider feverSlider;
    public Text feverText;
    public Image feverFillImage;

    [Header("Hit Visual Feedback")]
    public ParticleSystem normalHitEffect;
    public ParticleSystem doubleImpactHitEffect;
    public float wobbleStrength = 8f;
    public float wobbleReturnSpeed = 10f;

    private double currentHp;
    private double maxHp;
    private Quaternion initialRotation;
    private Quaternion targetRotationOffset = Quaternion.identity;
    private bool isProcessingDefeat;

    private void Awake()
    {
        initialRotation = transform.rotation;
    }

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnStageChanged += ResetBagForCurrentStage;
            GameManager.Instance.OnBuffsChanged += UpdateBuffHUD;
        }
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnStageChanged -= ResetBagForCurrentStage;
            GameManager.Instance.OnBuffsChanged -= UpdateBuffHUD;
        }
    }

    private void Start()
    {
        if (hpCanvasTransform != null)
        {
            Vector3 rigPos = new Vector3(-0.20f, -0.78f, -0.66f);
            GameObject rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig != null) rigPos = rig.transform.position;

            Vector3 dir = transform.position - rigPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            hpCanvasTransform.position = new Vector3(transform.position.x, 0.52f, transform.position.z) - right * 0.95f;
            hpCanvasTransform.localScale = new Vector3(0.0014f, 0.0014f, 0.0014f);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnStageChanged -= ResetBagForCurrentStage;
            GameManager.Instance.OnStageChanged += ResetBagForCurrentStage;
            GameManager.Instance.OnBuffsChanged -= UpdateBuffHUD;
            GameManager.Instance.OnBuffsChanged += UpdateBuffHUD;
        }
        ResetBagForCurrentStage();
        UpdateBuffHUD();
        EnsureOrangeHitEffect();
    }

    private void EnsureOrangeHitEffect()
    {
        if (normalHitEffect == null && BoxingComboManager.Instance != null)
        {
            normalHitEffect = BoxingComboManager.Instance.hitParticles;
        }

        if (doubleImpactHitEffect == null && normalHitEffect != null)
        {
            GameObject clone = Instantiate(normalHitEffect.gameObject, normalHitEffect.transform.parent);
            clone.name = "HitEffect_Orange";
            doubleImpactHitEffect = clone.GetComponent<ParticleSystem>();

            if (doubleImpactHitEffect != null)
            {
                var main = doubleImpactHitEffect.main;
                main.playOnAwake = false;
                main.startColor = new Color(1f, 0.42f, 0f, 1f); // #FF6A00
                main.startSizeMultiplier *= 1.25f;

                var emission = doubleImpactHitEffect.emission;
                if (emission.burstCount > 0)
                {
                    ParticleSystem.Burst burst = emission.GetBurst(0);
                    burst.count = Mathf.CeilToInt(burst.count.constant * 1.25f);
                    emission.SetBurst(0, burst);
                }
            }
        }
    }

    private void Update()
    {
        targetRotationOffset = Quaternion.Slerp(targetRotationOffset, Quaternion.identity, Time.deltaTime * wobbleReturnSpeed);
        transform.rotation = targetRotationOffset * initialRotation;
    }

    private void LateUpdate()
    {
        if (billboardToCamera && hpCanvasTransform != null && Camera.main != null)
        {
            Vector3 dirToCam = hpCanvasTransform.position - Camera.main.transform.position;
            dirToCam.y = 0f;
            if (dirToCam.sqrMagnitude > 0.001f)
            {
                hpCanvasTransform.rotation = Quaternion.LookRotation(dirToCam.normalized, Vector3.up);
            }
        }
    }

    public void ResetBagForCurrentStage()
    {
        if (GameManager.Instance == null)
        {
            maxHp = 100;
            currentHp = 100;
            UpdateHPUI("1단계: 루키 샌드백");
            return;
        }

        GameManager.BagStageData data = GameManager.Instance.GetCurrentStageData();
        maxHp = Math.Max(1.0, data.maxHp);
        currentHp = maxHp;
        isProcessingDefeat = false;

        int stageNum = GameManager.Instance.currentStageIndex + 1;
        UpdateHPUI($"{stageNum}단계: {data.stageName}");
    }

    public void TakeDamage(double damage)
    {
        TakeDamage(damage, transform.position, 1.0, false);
    }

    public void TakeDamage(double damage, Vector3 hitPoint)
    {
        TakeDamage(damage, hitPoint, 1.0, false);
    }

    public void TakeDamage(double damage, Vector3 hitPoint, double goldMultiplier, bool isDoubleImpact = false)
    {
        if (isProcessingDefeat || damage <= 0) return;

        currentHp = Math.Max(0.0, currentHp - damage);

        if (GameManager.Instance != null)
        {
            double goldGain = GameManager.Instance.GetGoldPerHit() * Math.Max(1.0, goldMultiplier);
            GameManager.Instance.AddGold(goldGain);
        }

        ApplyHitWobble(hitPoint);

        if (isDoubleImpact)
        {
            EnsureOrangeHitEffect();
            if (doubleImpactHitEffect != null)
            {
                doubleImpactHitEffect.transform.position = hitPoint;
                doubleImpactHitEffect.Play();
            }
        }

        if (currentHp <= 0.0)
        {
            isProcessingDefeat = true;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBagDefeated();
            }
            ResetBagForCurrentStage();
        }
        else
        {
            string stageLabel = GameManager.Instance != null
                ? $"{GameManager.Instance.currentStageIndex + 1}단계: {GameManager.Instance.GetCurrentStageData().stageName}"
                : "1단계: 루키 샌드백";
            UpdateHPUI(stageLabel);
        }
    }

    private void ApplyHitWobble(Vector3 hitPoint)
    {
        Vector3 pushDir = transform.position - hitPoint;
        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.0001f)
        {
            pushDir = transform.forward;
        }
        pushDir.Normalize();

        Vector3 tiltAxis = Vector3.Cross(Vector3.up, pushDir).normalized;
        if (tiltAxis.sqrMagnitude > 0.001f)
        {
            targetRotationOffset = Quaternion.AngleAxis(wobbleStrength, tiltAxis) * targetRotationOffset;
        }
    }

    private void UpdateHPUI(string stageLabel)
    {
        if (stageNameText != null)
        {
            stageNameText.text = stageLabel;
        }

        if (hpSlider != null)
        {
            hpSlider.minValue = 0f;
            hpSlider.maxValue = 1f;
            hpSlider.value = maxHp > 0 ? Mathf.Clamp01((float)(currentHp / maxHp)) : 0f;
        }

        if (hpText != null)
        {
            hpText.text = $"{GameManager.FormatNumber(currentHp)} / {GameManager.FormatNumber(maxHp)}";
        }
    }

    public void UpdateBuffHUD()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (adrenalineText != null)
        {
            if (gm.adrenalineLevel <= 0)
            {
                adrenalineText.text = "ADR: [미해금]";
                adrenalineText.color = new Color(0.6f, 0.65f, 0.72f, 1f);
            }
            else
            {
                int bonusPct = gm.currentAdrenalineStacks * 5;
                adrenalineText.text = $"ADR x{gm.currentAdrenalineStacks}/{gm.GetMaxAdrenalineStacks()} (+{bonusPct}%)";
                adrenalineText.color = gm.currentAdrenalineStacks > 0
                    ? new Color(1f, 0.6f, 0.2f, 1f)
                    : new Color(0.85f, 0.88f, 0.95f, 1f);
            }
        }

        if (feverSlider != null)
        {
            feverSlider.minValue = 0f;
            feverSlider.maxValue = 100f;
            feverSlider.value = gm.feverTimeLevel > 0 ? gm.feverGauge : 0f;
        }

        if (feverFillImage != null)
        {
            feverFillImage.color = gm.isFeverActive
                ? new Color(1f, 0.25f, 0.55f, 1f)
                : new Color(0.25f, 0.82f, 1f, 1f);
        }

        if (feverText != null)
        {
            if (gm.feverTimeLevel <= 0)
            {
                feverText.text = "FEVER: [미해금]";
            }
            else if (gm.isFeverActive)
            {
                feverText.text = $"★ FEVER TIME! {gm.feverTimeRemaining:F1}s ★";
            }
            else
            {
                feverText.text = $"FEVER {gm.feverGauge:F0}%";
            }
        }
    }
}
