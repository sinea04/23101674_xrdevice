using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Collider))]
public class DebugMaxButtonCube : MonoBehaviour
{
    [Header("Visual Feedback")]
    public Color idleColor = new Color(1f, 0.78f, 0.15f, 1f);
    public Color activatedColor = new Color(0.2f, 0.9f, 0.35f, 1f);
    public string labelText = "[TEST] 전체 만렙 버튼";

    [Header("Activation Settings")]
    public float triggerCooldown = 0.4f;
    public float fistTouchRadius = 0.15f;

    private Renderer cubeRenderer;
    private Material runtimeMaterial;
    private Collider cubeCollider;
    private Transform labelCanvasTransform;
    private XRSimpleInteractable simpleInteractable;
    private VRPunchHand[] punchHands;
    private float lastTriggerTime = -10f;

    private void Awake()
    {
        cubeCollider = GetComponent<Collider>();
        cubeRenderer = GetComponent<Renderer>();

        if (cubeRenderer != null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader != null)
            {
                runtimeMaterial = new Material(shader);
                runtimeMaterial.color = idleColor;
                cubeRenderer.sharedMaterial = runtimeMaterial;
            }
        }

        simpleInteractable = GetComponent<XRSimpleInteractable>();
        if (simpleInteractable == null)
        {
            simpleInteractable = gameObject.AddComponent<XRSimpleInteractable>();
        }
        simpleInteractable.selectEntered.AddListener(OnXRSelectEntered);

        CreateOverheadLabel();
    }

    private void Start()
    {
        punchHands = FindObjectsByType<VRPunchHand>(FindObjectsSortMode.None);
    }

    private void OnDestroy()
    {
        if (simpleInteractable != null)
        {
            simpleInteractable.selectEntered.RemoveListener(OnXRSelectEntered);
        }
    }

    private void Update()
    {
        if (punchHands != null && cubeCollider != null)
        {
            for (int i = 0; i < punchHands.Length; i++)
            {
                VRPunchHand hand = punchHands[i];
                if (hand == null || !hand.gameObject.activeInHierarchy) continue;

                Vector3 closest = cubeCollider.ClosestPoint(hand.transform.position);
                if (Vector3.Distance(hand.transform.position, closest) <= fistTouchRadius)
                {
                    TriggerMaxOut();
                    break;
                }
            }
        }

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
        {
            TriggerMaxOut();
        }
#endif
    }

    private void LateUpdate()
    {
        if (labelCanvasTransform != null && Camera.main != null)
        {
            Vector3 dir = labelCanvasTransform.position - Camera.main.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                labelCanvasTransform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<VRPunchHand>() != null || other.GetComponent<VRPunchHand>() != null)
        {
            TriggerMaxOut();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.collider.GetComponentInParent<VRPunchHand>() != null || collision.collider.GetComponent<VRPunchHand>() != null)
        {
            TriggerMaxOut();
        }
    }

    private void OnXRSelectEntered(SelectEnterEventArgs args)
    {
        TriggerMaxOut();
    }

    [ContextMenu("Trigger Max Out")]
    public void TriggerMaxOut()
    {
        if (Time.time - lastTriggerTime < triggerCooldown) return;
        lastTriggerTime = Time.time;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.MaxOutAllForDebug();
        }

        if (runtimeMaterial != null)
        {
            runtimeMaterial.color = activatedColor;
        }

        Debug.Log("[DEBUG] 모든 스탯 및 스킬 만렙 적용 완료!");
    }

    private void CreateOverheadLabel()
    {
        GameObject canvasGo = new GameObject("DebugMaxLabelCanvas");
        canvasGo.transform.SetParent(transform, false);
        canvasGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        canvasGo.transform.localScale = new Vector3(0.004f, 0.004f, 0.004f);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        if (Camera.main != null) canvas.worldCamera = Camera.main;

        RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(500f, 100f);

        GameObject textGo = new GameObject("LabelText", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(canvasGo.transform, false);
        Text txt = textGo.GetComponent<Text>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        txt.font = font;
        txt.text = labelText;
        txt.fontSize = 34;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = new Color(1f, 0.92f, 0.3f, 1f);
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform txtRect = txt.rectTransform;
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        labelCanvasTransform = canvasGo.transform;
    }
}
