using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum PunchType
{
    Jab,
    Hook,
    Uppercut
}

public class BoxingComboManager : MonoBehaviour
{
    public static BoxingComboManager Instance { get; private set; }

    [Header("Combo Settings")]
    public float comboResetTime = 2.2f;
    public float popupDuration = 0.8f;

    [Header("UI References")]
    public Transform comboCanvasTransform;
    public Text punchTypeText;
    public Text sequenceText;
    public Text comboBannerText;

    [Header("VFX & Audio")]
    public ParticleSystem hitParticles;
    public ParticleSystem comboParticles;
    public AudioSource audioSource;
    public AudioClip normalHitClip;
    public AudioClip comboHitClip;

    private readonly List<PunchType> recentPunches = new List<PunchType>();
    private float lastPunchTime = -10f;
    private Coroutine popupRoutine;
    private Vector3 baseCanvasLocalPos;
    private Vector3 initialCanvasWorldPos;
    private bool hasInitialPos;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
        if (normalHitClip == null)
        {
            normalHitClip = CreateSynthClip("NormalHitSynth", 160f, 70f, 0.09f);
        }
        if (comboHitClip == null)
        {
            comboHitClip = CreateSynthClip("ComboHitSynth", 440f, 880f, 0.25f);
        }
    }

    private void Start()
    {
        if (comboCanvasTransform != null)
        {
            PunchingBag bag = FindAnyObjectByType<PunchingBag>();
            if (bag != null)
            {
                Vector3 rigPos = new Vector3(-0.20f, -0.78f, -0.66f);
                GameObject rig = GameObject.Find("XR Origin (XR Rig)");
                if (rig != null) rigPos = rig.transform.position;

                Vector3 dir = bag.transform.position - rigPos;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                dir.Normalize();

                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                comboCanvasTransform.position = new Vector3(bag.transform.position.x, 0.52f, bag.transform.position.z) + right * 0.95f;
                comboCanvasTransform.localScale = new Vector3(0.0014f, 0.0014f, 0.0014f);
            }

            initialCanvasWorldPos = comboCanvasTransform.position;
            hasInitialPos = true;
        }
    }

    private void Update()
    {
        if (recentPunches.Count > 0 && Time.time - lastPunchTime > comboResetTime)
        {
            recentPunches.Clear();
            if (sequenceText != null) sequenceText.text = "";
        }
    }

    private void LateUpdate()
    {
        if (comboCanvasTransform != null && Camera.main != null)
        {
            Vector3 dir = comboCanvasTransform.position - Camera.main.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                comboCanvasTransform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }
    }

    public void RegisterPunch(PunchType punchType, Vector3 hitPoint, out float damageMultiplier, out float goldMultiplier, bool suppressNormalVfx = false)
    {
        if (Time.time - lastPunchTime > comboResetTime)
        {
            recentPunches.Clear();
        }

        lastPunchTime = Time.time;
        recentPunches.Add(punchType);

        GetTechniqueBaseMultipliers(punchType, out damageMultiplier, out goldMultiplier);

        string comboBanner = null;
        Color comboColor = Color.white;
        bool triggeredCombo = false;

        int count = recentPunches.Count;

        // 1. Champion Combo: Jab -> Hook -> Uppercut (DMG x3.5, Fever +25%)
        if (count >= 3 &&
            recentPunches[count - 3] == PunchType.Jab &&
            recentPunches[count - 2] == PunchType.Hook &&
            recentPunches[count - 1] == PunchType.Uppercut)
        {
            damageMultiplier *= 3.5f;
            comboBanner = "CHAMPION COMBO x3.5! (+25% FEVER)";
            comboColor = new Color(0.25f, 0.92f, 1f, 1f);
            triggeredCombo = true;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddFeverGauge(25f);
            }
            recentPunches.Clear();
        }
        // 2. Body-Hook: Jab -> Hook (DMG x2.0, Adrenaline +2 stacks)
        // Keep [Jab, Hook] in buffer so Uppercut can still chain into Champion Combo!
        else if (count >= 2 &&
                 recentPunches[count - 2] == PunchType.Jab &&
                 recentPunches[count - 1] == PunchType.Hook)
        {
            damageMultiplier *= 2.0f;
            comboBanner = "BODY-HOOK x2.0! (+2 ADR)";
            comboColor = new Color(1f, 0.55f, 0.2f, 1f);
            triggeredCombo = true;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddAdrenalineStacks(2);
            }
            // Trim older entries before [Jab, Hook]
            if (recentPunches.Count > 2)
            {
                recentPunches.RemoveRange(0, recentPunches.Count - 2);
            }
        }
        // 3. One-Two: Jab -> Jab (DMG x1.5, GOLD x1.3)
        else if (count >= 2 &&
                 recentPunches[count - 2] == PunchType.Jab &&
                 recentPunches[count - 1] == PunchType.Jab)
        {
            damageMultiplier *= 1.5f;
            goldMultiplier *= 1.3f;
            comboBanner = "ONE-TWO x1.5! (GOLD x1.3)";
            comboColor = new Color(1f, 0.85f, 0.2f, 1f);
            triggeredCombo = true;

            recentPunches.Clear();
        }
        else if (recentPunches.Count > 3)
        {
            recentPunches.RemoveAt(0);
        }

        ShowFloatingFeedback(punchType, comboBanner, comboColor);

        if (triggeredCombo)
        {
            PlayComboFeedback(hitPoint, comboColor);
        }
        else
        {
            PlayNormalFeedback(hitPoint, suppressNormalVfx);
        }
    }

    private void GetTechniqueBaseMultipliers(PunchType punchType, out float dmgMult, out float goldMult)
    {
        switch (punchType)
        {
            case PunchType.Uppercut:
                dmgMult = 1.40f;
                goldMult = 1.00f;
                break;
            case PunchType.Hook:
                dmgMult = 1.25f;
                goldMult = 1.00f;
                break;
            case PunchType.Jab:
            default:
                dmgMult = 1.00f;
                goldMult = 1.00f;
                break;
        }
    }

    public static string GetTechDisplayName(PunchType type)
    {
        switch (type)
        {
            case PunchType.Jab: return "JAB!";
            case PunchType.Hook: return "HOOK!";
            case PunchType.Uppercut: return "UPPERCUT!";
            default: return type.ToString().ToUpper();
        }
    }

    public static string GetKoreanName(PunchType type)
    {
        switch (type)
        {
            case PunchType.Jab: return "잽";
            case PunchType.Hook: return "훅";
            case PunchType.Uppercut: return "어퍼컷";
            default: return type.ToString();
        }
    }

    private void ShowFloatingFeedback(PunchType punchType, string comboBanner, Color comboColor)
    {
        if (punchTypeText != null)
        {
            punchTypeText.text = GetTechDisplayName(punchType);
            punchTypeText.color = punchType switch
            {
                PunchType.Uppercut => new Color(1f, 0.45f, 0.25f, 1f),
                PunchType.Hook => new Color(0.35f, 0.85f, 1f, 1f),
                _ => Color.white
            };
        }

        if (sequenceText != null)
        {
            if (recentPunches.Count > 0)
            {
                string[] labels = new string[recentPunches.Count];
                for (int i = 0; i < recentPunches.Count; i++)
                    labels[i] = GetKoreanName(recentPunches[i]);
                sequenceText.text = string.Join(" → ", labels);
            }
            else
            {
                sequenceText.text = "";
            }
        }

        if (comboBannerText != null)
        {
            comboBannerText.text = string.IsNullOrEmpty(comboBanner) ? "" : comboBanner;
            comboBannerText.color = comboColor;
        }

        if (popupRoutine != null) StopCoroutine(popupRoutine);
        popupRoutine = StartCoroutine(FloatAndClearRoutine(popupDuration));
    }

    private IEnumerator FloatAndClearRoutine(float duration)
    {
        if (comboCanvasTransform != null && !hasInitialPos)
        {
            initialCanvasWorldPos = comboCanvasTransform.position;
            hasInitialPos = true;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (comboCanvasTransform != null && hasInitialPos)
            {
                comboCanvasTransform.position = initialCanvasWorldPos + Vector3.up * (0.08f * t);
            }
            yield return null;
        }

        if (comboCanvasTransform != null && hasInitialPos)
        {
            comboCanvasTransform.position = initialCanvasWorldPos;
        }
        if (punchTypeText != null) punchTypeText.text = "";
        if (comboBannerText != null) comboBannerText.text = "";
    }

    private void PlayNormalFeedback(Vector3 hitPoint, bool suppressNormalVfx = false)
    {
        if (!suppressNormalVfx && hitParticles != null)
        {
            hitParticles.transform.position = hitPoint;
            hitParticles.Play();
        }
        if (audioSource != null && normalHitClip != null)
        {
            audioSource.PlayOneShot(normalHitClip, 0.7f);
        }
    }

    private void PlayComboFeedback(Vector3 hitPoint, Color accentColor)
    {
        if (comboParticles != null)
        {
            var main = comboParticles.main;
            main.startColor = accentColor;
            comboParticles.transform.position = hitPoint;
            comboParticles.Play();
        }
        if (audioSource != null && comboHitClip != null)
        {
            audioSource.PlayOneShot(comboHitClip, 0.9f);
        }
    }

    private static AudioClip CreateSynthClip(string name, float startFreq, float endFreq, float duration)
    {
        int sampleRate = 22050;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            float env = 1f - t;
            samples[i] = Mathf.Sin(2f * Mathf.PI * freq * ((float)i / sampleRate)) * env * 0.4f;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
