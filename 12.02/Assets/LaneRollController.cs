using UnityEngine;

public class LaneRollController : MonoBehaviour
{
    [Header("수평 속도 보정 (선택)")]
    [Tooltip("위로 솟구치려던 힘을 앞으로 가는 힘으로 일부 전환할지 여부")]
    [SerializeField] private bool convertUpwardToForward = true;

    private void OnTriggerStay(Collider other)
    {
        // 볼링공 태그 확인 (또는 Rigidbody 유무로 판별)
        if (other.CompareTag("BowlingBall"))
        {
            Rigidbody rb = other.attachedRigidbody;
            if (rb == null) return;

            Vector3 vel = rb.linearVelocity;

            // 공이 위로 뜨려고 할 때 (Y 속도가 양수일 때)
            if (vel.y > 0f)
            {
                if (convertUpwardToForward)
                {
                    // 위로 던진 에너지가 아깝지 않게 수평 속도에 살짝 더해줌
                    float speed = vel.magnitude;
                    vel.y = 0f;
                    vel = vel.normalized * speed;
                }
                else
                {
                    // 단순히 수직 상승 속도만 제거 (중력 낙하는 유지)
                    vel.y = 0f;
                }

                rb.linearVelocity = vel;
            }
        }
    }
}