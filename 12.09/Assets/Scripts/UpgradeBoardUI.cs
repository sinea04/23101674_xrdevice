using UnityEngine;
using UnityEngine.UI;

public class UpgradeBoardUI : MonoBehaviour
{
    [Header("Top Header UI")]
    public Text goldText;
    public Text stageText;
    public Button prevStageButton;
    public Button nextStageButton;

    [Header("Fist Damage Upgrade UI")]
    public Text fistDamageInfoText;
    public Button fistDamageUpgradeButton;
    public Text fistDamageButtonLabel;

    [Header("Gold Per Hit Upgrade UI")]
    public Text goldPerHitInfoText;
    public Button goldPerHitUpgradeButton;
    public Text goldPerHitButtonLabel;

    [Header("Special Skill 1: Double Impact")]
    public Text doubleImpactInfoText;
    public Button doubleImpactButton;
    public Text doubleImpactButtonLabel;

    [Header("Special Skill 2: Adrenaline")]
    public Text adrenalineInfoText;
    public Button adrenalineButton;
    public Text adrenalineButtonLabel;

    [Header("Special Skill 3: Fever Time")]
    public Text feverTimeInfoText;
    public Button feverTimeButton;
    public Text feverTimeButtonLabel;

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDataChanged += RefreshUI;
            RefreshUI();
        }
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDataChanged -= RefreshUI;
        }
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDataChanged -= RefreshUI;
            GameManager.Instance.OnDataChanged += RefreshUI;
            RefreshUI();
        }
    }

    public void OnClickPrevStage()
    {
        if (GameManager.Instance != null) GameManager.Instance.SelectPreviousStage();
    }

    public void OnClickNextStage()
    {
        if (GameManager.Instance != null) GameManager.Instance.SelectNextStage();
    }

    public void OnClickUpgradePunchDamage()
    {
        if (GameManager.Instance != null) GameManager.Instance.TryUpgradePunchDamage();
    }

    public void OnClickUpgradeGoldPerHit()
    {
        if (GameManager.Instance != null) GameManager.Instance.TryUpgradeGoldPerHit();
    }

    public void OnClickUpgradeDoubleImpact()
    {
        if (GameManager.Instance != null) GameManager.Instance.TryUpgradeDoubleImpact();
    }

    public void OnClickUpgradeAdrenaline()
    {
        if (GameManager.Instance != null) GameManager.Instance.TryUpgradeAdrenaline();
    }

    public void OnClickUpgradeFeverTime()
    {
        if (GameManager.Instance != null) GameManager.Instance.TryUpgradeFeverTime();
    }

    public void RefreshUI()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (goldText != null)
            goldText.text = $"보유 골드: {GameManager.FormatNumber(gm.currentGold)} G";

        if (stageText != null)
        {
            GameManager.BagStageData stageData = gm.GetCurrentStageData();
            stageText.text = $"{gm.currentStageIndex + 1}단계 / {gm.TotalStages}단계 ({stageData.stageName})";
        }

        if (prevStageButton != null)
            prevStageButton.interactable = gm.currentStageIndex > 0;

        if (nextStageButton != null)
            nextStageButton.interactable = (gm.currentStageIndex + 1) < gm.maxUnlockedStage &&
                                           (gm.currentStageIndex + 1) < gm.TotalStages;

        double dmg = gm.GetPunchDamage();
        double dmgCost = gm.GetPunchDamageUpgradeCost();
        if (fistDamageInfoText != null)
            fistDamageInfoText.text = $"Lv.{gm.punchDamageLevel}  |  데미지: {GameManager.FormatNumber(dmg)}";
        if (fistDamageButtonLabel != null)
            fistDamageButtonLabel.text = $"강화하기 ({GameManager.FormatNumber(dmgCost)} G)";
        if (fistDamageUpgradeButton != null)
            fistDamageUpgradeButton.interactable = gm.currentGold >= dmgCost;

        double gph = gm.GetGoldPerHit();
        double gphCost = gm.GetGoldPerHitUpgradeCost();
        if (goldPerHitInfoText != null)
            goldPerHitInfoText.text = $"Lv.{gm.goldPerHitLevel}  |  타격당 +{GameManager.FormatNumber(gph)} G";
        if (goldPerHitButtonLabel != null)
            goldPerHitButtonLabel.text = $"강화하기 ({GameManager.FormatNumber(gphCost)} G)";
        if (goldPerHitUpgradeButton != null)
            goldPerHitUpgradeButton.interactable = gm.currentGold >= gphCost;

        RefreshSpecialSkillsUI(gm);
    }

    private void RefreshSpecialSkillsUI(GameManager gm)
    {
        // 1. Double Impact
        bool diMax = gm.doubleImpactLevel >= GameManager.MaxDoubleImpactLevel;
        double diCost = gm.GetDoubleImpactCost();
        if (doubleImpactInfoText != null)
        {
            doubleImpactInfoText.text = gm.doubleImpactLevel <= 0
                ? "[미해금]  2연타 확률 15%"
                : $"Lv.{gm.doubleImpactLevel}  |  2연타 {(gm.GetDoubleImpactChance() * 100f):F1}%";
        }
        if (doubleImpactButtonLabel != null)
        {
            doubleImpactButtonLabel.text = diMax
                ? "MAX 레벨"
                : (gm.doubleImpactLevel <= 0 ? $"해금 ({GameManager.FormatNumber(diCost)} G)" : $"강화 ({GameManager.FormatNumber(diCost)} G)");
        }
        if (doubleImpactButton != null)
            doubleImpactButton.interactable = !diMax && gm.currentGold >= diCost;

        // 2. Adrenaline
        double adrCost = gm.GetAdrenalineCost();
        if (adrenalineInfoText != null)
        {
            adrenalineInfoText.text = gm.adrenalineLevel <= 0
                ? "[미해금]  스택당 +5% (최대20)"
                : $"Lv.{gm.adrenalineLevel}  |  최대 {gm.GetMaxAdrenalineStacks()}스택";
        }
        if (adrenalineButtonLabel != null)
        {
            adrenalineButtonLabel.text = gm.adrenalineLevel <= 0
                ? $"해금 ({GameManager.FormatNumber(adrCost)} G)"
                : $"강화 ({GameManager.FormatNumber(adrCost)} G)";
        }
        if (adrenalineButton != null)
            adrenalineButton.interactable = gm.currentGold >= adrCost;

        // 3. Fever Time
        bool fevMax = gm.feverTimeLevel >= gm.maxFeverLevel;
        double fevCost = gm.GetFeverTimeCost();
        if (feverTimeInfoText != null)
        {
            feverTimeInfoText.text = gm.feverTimeLevel <= 0
                ? $"[미해금]  {gm.feverBaseDuration:0.##}초 (+{gm.feverDurationPerLevel:0.##}초/Lv, 최대 10초)"
                : $"Lv.{gm.feverTimeLevel}/{gm.maxFeverLevel}  |  지속 {gm.GetFeverDuration():0.##}초";
        }
        if (feverTimeButtonLabel != null)
        {
            feverTimeButtonLabel.text = fevMax
                ? "MAX 레벨"
                : (gm.feverTimeLevel <= 0 ? $"해금 ({GameManager.FormatNumber(fevCost)} G)" : $"강화 ({GameManager.FormatNumber(fevCost)} G)");
        }
        if (feverTimeButton != null)
            feverTimeButton.interactable = !fevMax && gm.currentGold >= fevCost;
    }
}
