using UnityEngine;

public class BowlingPin : MonoBehaviour
{
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0, -0.1f, 0);
    private Rigidbody rb;
    private Vector3 initialPosition;
    private Quaternion initialRotation;

    public bool IsKnockedDown { get; private set; }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centerOfMassOffset;
        initialPosition = transform.position;
        initialRotation = transform.rotation;
    }

    public bool CheckKnockedDown()
    {
        // 핀의 로컬 Up 벡터와 월드 Up 벡터의 각도가 45도 이상 기울어졌거나, 레인 아래로 떨어졌을 때
        float tiltAngle = Vector3.Angle(transform.up, Vector3.up);
        if (tiltAngle > 45f || transform.position.y < initialPosition.y - 0.3f)
        {
            IsKnockedDown = true;
        }
        return IsKnockedDown;
    }

    public void ResetPin()
    {
        IsKnockedDown = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.position = initialPosition;
        transform.rotation = initialRotation;
        gameObject.SetActive(true);
    }
}