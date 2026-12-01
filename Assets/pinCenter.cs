using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PinCenterOfMass : MonoBehaviour
{
    [Header("로컬 기준 무게중심 오프셋")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, 0.13f, 0f);
    
    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centerOfMassOffset;
    }

    private void OnValidate()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centerOfMassOffset;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 worldCenterOfMass = transform.TransformPoint(centerOfMassOffset);
        Gizmos.DrawSphere(worldCenterOfMass, 0.025f);
    }
}