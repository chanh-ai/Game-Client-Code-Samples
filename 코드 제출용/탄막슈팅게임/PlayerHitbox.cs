using UnityEngine;

public class PlayerHitbox : MonoBehaviour
{
    // 부모 Player 오브젝트에 붙어 있는 체력 스크립트
    private PlayerHealth playerHealth;

    void Start()
    {
        // Hitbox의 부모 오브젝트들 중 PlayerHealth를 찾음
        playerHealth = GetComponentInParent<PlayerHealth>();
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        // 충돌한 오브젝트에서 BossBulletBase 스크립트를 찾음
        BossBulletBase bossBullet = collision.GetComponent<BossBulletBase>();

        // BossBulletBase가 없다면 보스 탄환이 아니므로 무시
        if (bossBullet == null)
        {
            return;
        }

        // PlayerHealth가 없다면 데미지 처리 불가
        if (playerHealth == null)
        {
            return;
        }

        // 플레이어에게 보스 탄환 데미지 적용
        playerHealth.TakeDamage(bossBullet.damage);

        // 충돌한 보스 탄환 비활성화
        if(!collision.CompareTag("BossBeam"))
            collision.gameObject.SetActive(false);
    }
}
