using UnityEngine;

public class BombBullet : MonoBehaviour
{
    [Header("Move Settings")]
    public float speed = 8f; // 폭탄 이동 속도

    [Header("Damage Settings")]
    public int damage = 50; // 보스에게 줄 데미지

    [Header("Explosion Settings")]
    public float explosionRadius = 3f; // 폭발 범위

    void Update()
    {
        // 위 방향으로 이동
        transform.Translate(
            Vector3.up * speed * Time.deltaTime,
            Space.Self);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        // 보스와 충돌 시 폭발
        if (collision.CompareTag("Boss"))
        {
            Explode(collision.transform);
        }
    }

    void Explode(Transform boss)
    {
        // 보스 체력 스크립트 가져오기
        BossHealth bossHealth =
            boss.GetComponent<BossHealth>();

        // 보스 데미지 적용
        if (bossHealth != null)
        {
            bossHealth.TakeDamage(damage);
        }

        // 주변 오브젝트 검색
        Collider2D[] hits =
            Physics2D.OverlapCircleAll(
                transform.position,
                explosionRadius);

        // 폭발 범위 내 오브젝트 검사
        foreach (Collider2D hit in hits)
        {
            // 보스 탄환인지 확인
            BossBulletBase bullet =
                hit.GetComponent<BossBulletBase>();

            if (bullet != null)
            {
                // 보스 탄환 제거
                hit.gameObject.SetActive(false);
            }
        }

        // 폭탄 제거
        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        // 폭발 범위 확인용 기즈모
        Gizmos.color = Color.red;

        Gizmos.DrawWireSphere(
            transform.position,
            explosionRadius);
    }
}
