using System;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Serializable]
    public struct BagStageData
    {
        public string stageName;
        public double maxHp;
        public double rewardMoney;
    }

    [Header("Currency")]
    public double currentGold = 0;

    [Header("Basic Upgrade Levels")]
    public int punchDamageLevel = 1;
    public int goldPerHitLevel = 1;

    [Header("Special Skill Levels (0 = Locked)")]
    public int doubleImpactLevel = 0;
    public int adrenalineLevel = 0;
    public int feverTimeLevel = 0;

    [Header("Runtime Buff States")]
    public int currentAdrenalineStacks = 0;
    public float adrenalineDecayDelay = 2.5f;
    public int maxFeverLevel = 10;
    public float feverBaseDuration = 5.0f;
    public float feverDurationPerLevel = 5.0f / 9.0f;
    public float feverGauge = 0f;
    public bool isFeverActive = false;
    public float feverTimeRemaining = 0f;

    [Header("Adrenaline Full-Stack Aura")]
    public GameObject adrenalineAuraPrefab;
    public GameObject adrenalineAuraEffect;
    private ParticleSystem adrenalineAuraParticles;
    private bool isAuraPlaying;

    [Header("Stage Progression")]
    public int currentStageIndex = 0;
    public int maxUnlockedStage = 1;

    [Header("XR Rig Y-Axis Lock")]
    public bool lockXROriginY = true;
    public Transform xrOriginTransform;
    private float lockedRigY;
    private bool hasLockedRigY;

    [Header("10-Stage Punching Bag Data")]
    public BagStageData[] stages = new BagStageData[]
    {
        new BagStageData { stageName = "루키 샌드백",       maxHp = 100,        rewardMoney = 30 },
        new BagStageData { stageName = "아마추어 샌드백",   maxHp = 350,        rewardMoney = 90 },
        new BagStageData { stageName = "프로 입문 샌드백",  maxHp = 1200,       rewardMoney = 280 },
        new BagStageData { stageName = "체급 챔피언 백",    maxHp = 4000,       rewardMoney = 900 },
        new BagStageData { stageName = "헤비급 샌드백",     maxHp = 14000,      rewardMoney = 3000 },
        new BagStageData { stageName = "강철 코어 백",      maxHp = 50000,      rewardMoney = 10000 },
        new BagStageData { stageName = "티타늄 샌드백",     maxHp = 180000,     rewardMoney = 35000 },
        new BagStageData { stageName = "마스터의 벽",       maxHp = 650000,     rewardMoney = 120000 },
        new BagStageData { stageName = "전설의 챔피언 백",  maxHp = 2500000,    rewardMoney = 450000 },
        new BagStageData { stageName = "궁극의 갓 샌드백",  maxHp = 12000000,   rewardMoney = 2500000 }
    };

    private float lastHitTimestamp = -10f;

    public event Action OnDataChanged;
    public event Action OnStageChanged;
    public event Action OnBuffsChanged;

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
        InitRigYLock();
        InitAdrenalineAura();
        NotifyDataChanged();
        OnBuffsChanged?.Invoke();
    }

    private void InitAdrenalineAura()
    {
        if (adrenalineAuraEffect == null && adrenalineAuraPrefab != null && Camera.main != null)
        {
            adrenalineAuraEffect = Instantiate(adrenalineAuraPrefab, Camera.main.transform);
            adrenalineAuraEffect.name = "AdrenalineBodyAura";
            adrenalineAuraEffect.transform.localPosition = new Vector3(0f, -0.35f, 0.12f);
            adrenalineAuraEffect.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            // Disable any MeshColliders in the flipbook prefab so they don't interfere with VR physics/rays
            foreach (Collider col in adrenalineAuraEffect.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }
        }

        if (adrenalineAuraEffect != null)
        {
            adrenalineAuraParticles = adrenalineAuraEffect.GetComponentInChildren<ParticleSystem>(true);
            if (adrenalineAuraParticles == null)
            {
                GameObject psGo = new GameObject("AdrenalineRimParticles");
                psGo.transform.SetParent(adrenalineAuraEffect.transform, false);
                adrenalineAuraParticles = psGo.AddComponent<ParticleSystem>();

                var main = adrenalineAuraParticles.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.playOnAwake = false;
                main.startLifetime = 0.8f;
                main.startSpeed = 0.8f;
                main.startSize = 0.08f;
                main.startColor = new Color(1f, 0.25f, 0.1f, 0.45f);

                var emission = adrenalineAuraParticles.emission;
                emission.rateOverTime = 24f;

                var shape = adrenalineAuraParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.48f;
                shape.radiusThickness = 0.15f;

                var renderer = psGo.GetComponent<ParticleSystemRenderer>();
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (pShader == null) pShader = Shader.Find("Particles/Standard Unlit");
                if (pShader != null && renderer != null)
                {
                    renderer.sharedMaterial = new Material(pShader);
                }
            }
            else
            {
                var main = adrenalineAuraParticles.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.playOnAwake = false;
            }

            adrenalineAuraEffect.SetActive(false);
            isAuraPlaying = false;
        }
    }

    private void UpdateAdrenalineAuraState()
    {
        if (adrenalineAuraEffect == null) return;

        bool shouldPlay = adrenalineLevel > 0 && currentAdrenalineStacks > 20;
        if (shouldPlay && !isAuraPlaying)
        {
            isAuraPlaying = true;
            adrenalineAuraEffect.SetActive(true);
            if (adrenalineAuraParticles != null) adrenalineAuraParticles.Play();
        }
        else if (!shouldPlay && isAuraPlaying)
        {
            isAuraPlaying = false;
            if (adrenalineAuraParticles != null) adrenalineAuraParticles.Stop();
            adrenalineAuraEffect.SetActive(false);
        }
    }

    private void InitRigYLock()
    {
        if (!lockXROriginY) return;

        if (xrOriginTransform == null)
        {
            GameObject rigGo = GameObject.Find("XR Origin (XR Rig)");
            if (rigGo != null) xrOriginTransform = rigGo.transform;
        }

        if (xrOriginTransform != null)
        {
            lockedRigY = xrOriginTransform.position.y;
            hasLockedRigY = true;

            // Disable any XRI GravityProvider under XR Origin so it doesn't pull the rig down
            foreach (Behaviour b in xrOriginTransform.GetComponentsInChildren<Behaviour>(true))
            {
                if (b != null && b.GetType().Name.Contains("Gravity"))
                {
                    b.enabled = false;
                }
            }
        }
    }

    private void EnforceRigYLock()
    {
        if (!lockXROriginY || !hasLockedRigY || xrOriginTransform == null) return;

        Vector3 pos = xrOriginTransform.position;
        if (!Mathf.Approximately(pos.y, lockedRigY))
        {
            pos.y = lockedRigY;
            xrOriginTransform.position = pos;
        }
    }

    private void FixedUpdate()
    {
        EnforceRigYLock();
    }

    private void LateUpdate()
    {
        EnforceRigYLock();
    }

    private void Update()
    {
        EnforceRigYLock();
        bool buffUpdated = false;

        if (adrenalineLevel > 0 && currentAdrenalineStacks > 0)
        {
            if (Time.time - lastHitTimestamp >= adrenalineDecayDelay)
            {
                currentAdrenalineStacks = 0;
                UpdateAdrenalineAuraState();
                buffUpdated = true;
            }
        }

        if (isFeverActive)
        {
            feverTimeRemaining -= Time.deltaTime;
            float totalDur = Mathf.Max(0.1f, GetFeverDuration());
            feverGauge = Mathf.Clamp01(feverTimeRemaining / totalDur) * 100f;

            if (feverTimeRemaining <= 0f)
            {
                isFeverActive = false;
                feverTimeRemaining = 0f;
                feverGauge = 0f;
            }
            buffUpdated = true;
        }

        if (buffUpdated)
        {
            OnBuffsChanged?.Invoke();
        }
    }

    // --- Basic Stats ---
    public double GetPunchDamage()
    {
        return 10.0 * Math.Pow(1.35, punchDamageLevel - 1);
    }

    public double GetPunchDamageUpgradeCost()
    {
        return Math.Round(25.0 * Math.Pow(1.42, punchDamageLevel - 1));
    }

    public double GetGoldPerHit()
    {
        return 1.0 * Math.Pow(1.32, goldPerHitLevel - 1);
    }

    public double GetGoldPerHitUpgradeCost()
    {
        return Math.Round(30.0 * Math.Pow(1.45, goldPerHitLevel - 1));
    }

    // --- Special Skill 1: Double Impact ---
    public const int MaxDoubleImpactLevel = 10;

    public float GetDoubleImpactChance()
    {
        if (doubleImpactLevel <= 0) return 0f;
        return Mathf.Clamp01(0.15f + (doubleImpactLevel - 1) * 0.095f);
    }

    public double GetDoubleImpactCost()
    {
        if (doubleImpactLevel <= 0) return 500.0;
        return Math.Round(500.0 * Math.Pow(2.2, doubleImpactLevel));
    }

    public bool RollDoubleImpact()
    {
        float chance = GetDoubleImpactChance();
        if (chance <= 0f) return false;
        return UnityEngine.Random.value <= chance;
    }

    // --- Special Skill 2: Adrenaline ---
    public int GetMaxAdrenalineStacks()
    {
        if (adrenalineLevel <= 0) return 0;
        return 20 + (adrenalineLevel - 1) * 5;
    }

    public double GetAdrenalineCost()
    {
        if (adrenalineLevel <= 0) return 2000.0;
        return Math.Round(2000.0 * Math.Pow(2.5, adrenalineLevel));
    }

    public double GetAdrenalineDamageMultiplier()
    {
        if (adrenalineLevel <= 0) return 1.0;
        return 1.0 + currentAdrenalineStacks * 0.05;
    }

    // --- Special Skill 3: Fever Time ---
    public float GetFeverDuration()
    {
        if (feverTimeLevel <= 0) return 0f;
        if (feverTimeLevel >= maxFeverLevel) return 10.0f;
        float t = Mathf.Clamp01((float)(feverTimeLevel - 1) / Mathf.Max(1, maxFeverLevel - 1));
        return Mathf.Min(10.0f, Mathf.Lerp(feverBaseDuration, 10.0f, t));
    }

    public double GetFeverTimeCost()
    {
        if (feverTimeLevel <= 0) return 15000.0;
        return Math.Round(15000.0 * Math.Pow(3.0, feverTimeLevel));
    }

    public double GetFeverDamageMultiplier()
    {
        return isFeverActive ? 2.5 : 1.0;
    }

    public double GetFeverGoldMultiplier()
    {
        return isFeverActive ? 1.5 : 1.0;
    }

    public float GetEffectiveHitCooldown(float normalCooldown)
    {
        return isFeverActive ? 0.05f : normalCooldown;
    }

    // --- Hit Buff Progression ---
    public void RegisterValidHitForBuffs()
    {
        lastHitTimestamp = Time.time;

        if (adrenalineLevel > 0)
        {
            int maxStacks = GetMaxAdrenalineStacks();
            if (currentAdrenalineStacks < maxStacks)
            {
                currentAdrenalineStacks = Mathf.Min(maxStacks, currentAdrenalineStacks + 1);
            }
        }

        if (feverTimeLevel > 0 && !isFeverActive)
        {
            AddFeverGauge(4f);
        }

        UpdateAdrenalineAuraState();
        OnBuffsChanged?.Invoke();
    }

    public void AddAdrenalineStacks(int bonusStacks)
    {
        if (adrenalineLevel <= 0 || bonusStacks <= 0) return;
        lastHitTimestamp = Time.time;
        int maxStacks = GetMaxAdrenalineStacks();
        currentAdrenalineStacks = Mathf.Min(maxStacks, currentAdrenalineStacks + bonusStacks);
        UpdateAdrenalineAuraState();
        OnBuffsChanged?.Invoke();
    }

    public void AddFeverGauge(float percent)
    {
        if (feverTimeLevel <= 0 || isFeverActive || percent <= 0f) return;

        feverGauge = Mathf.Clamp(feverGauge + percent, 0f, 100f);
        if (feverGauge >= 100f)
        {
            isFeverActive = true;
            feverTimeRemaining = GetFeverDuration();
        }
        OnBuffsChanged?.Invoke();
    }

    // --- Stage & Currency ---
    public BagStageData GetCurrentStageData()
    {
        if (stages == null || stages.Length == 0)
        {
            return new BagStageData { stageName = "기본 샌드백", maxHp = 100, rewardMoney = 30 };
        }
        int clamped = Mathf.Clamp(currentStageIndex, 0, stages.Length - 1);
        return stages[clamped];
    }

    public int TotalStages => stages != null ? stages.Length : 0;

    public void AddGold(double amount)
    {
        if (amount <= 0) return;
        currentGold += amount * GetFeverGoldMultiplier();
        NotifyDataChanged();
    }

    public bool TryUpgradePunchDamage()
    {
        double cost = GetPunchDamageUpgradeCost();
        if (currentGold < cost) return false;
        currentGold -= cost;
        punchDamageLevel++;
        NotifyDataChanged();
        return true;
    }

    public bool TryUpgradeGoldPerHit()
    {
        double cost = GetGoldPerHitUpgradeCost();
        if (currentGold < cost) return false;
        currentGold -= cost;
        goldPerHitLevel++;
        NotifyDataChanged();
        return true;
    }

    public bool TryUpgradeDoubleImpact()
    {
        if (doubleImpactLevel >= MaxDoubleImpactLevel) return false;
        double cost = GetDoubleImpactCost();
        if (currentGold < cost) return false;
        currentGold -= cost;
        doubleImpactLevel++;
        NotifyDataChanged();
        return true;
    }

    public bool TryUpgradeAdrenaline()
    {
        double cost = GetAdrenalineCost();
        if (currentGold < cost) return false;
        currentGold -= cost;
        adrenalineLevel++;
        UpdateAdrenalineAuraState();
        NotifyDataChanged();
        OnBuffsChanged?.Invoke();
        return true;
    }

    public bool TryUpgradeFeverTime()
    {
        if (feverTimeLevel >= maxFeverLevel) return false;
        double cost = GetFeverTimeCost();
        if (currentGold < cost) return false;
        currentGold -= cost;
        feverTimeLevel++;
        NotifyDataChanged();
        OnBuffsChanged?.Invoke();
        return true;
    }

    public void SelectPreviousStage()
    {
        if (currentStageIndex <= 0) return;
        currentStageIndex--;
        OnStageChanged?.Invoke();
        NotifyDataChanged();
    }

    public void SelectNextStage()
    {
        if (currentStageIndex + 1 >= maxUnlockedStage) return;
        if (currentStageIndex + 1 >= TotalStages) return;

        currentStageIndex++;
        OnStageChanged?.Invoke();
        NotifyDataChanged();
    }

    public void OnBagDefeated()
    {
        BagStageData data = GetCurrentStageData();
        currentGold += data.rewardMoney * GetFeverGoldMultiplier();

        if (currentStageIndex + 1 >= maxUnlockedStage && maxUnlockedStage < TotalStages)
        {
            maxUnlockedStage++;
        }

        NotifyDataChanged();
    }

    public void NotifyDataChanged()
    {
        OnDataChanged?.Invoke();
    }

    [ContextMenu("Debug: Max Out All")]
    public void MaxOutAllForDebug()
    {
        punchDamageLevel = 50;
        goldPerHitLevel = 50;
        doubleImpactLevel = MaxDoubleImpactLevel;
        adrenalineLevel = 10;
        feverTimeLevel = maxFeverLevel;
        maxUnlockedStage = Math.Max(1, TotalStages);
        currentGold += 999999999.0;

        UpdateAdrenalineAuraState();
        NotifyDataChanged();
        OnBuffsChanged?.Invoke();

        UpgradeBoardUI board = FindAnyObjectByType<UpgradeBoardUI>();
        if (board != null)
        {
            board.RefreshUI();
        }
    }

    public static string FormatNumber(double value)
    {
        if (value < 0) value = 0;
        if (value < 10000.0)
        {
            return Math.Floor(value).ToString("N0");
        }
        if (value < 1000000.0)
        {
            return (value / 1000.0).ToString("F2") + "K";
        }
        if (value < 1000000000.0)
        {
            return (value / 1000000.0).ToString("F2") + "M";
        }
        return (value / 1000000000.0).ToString("F2") + "B";
    }
}
