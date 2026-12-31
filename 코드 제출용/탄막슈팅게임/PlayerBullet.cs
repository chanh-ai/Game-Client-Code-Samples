using UnityEngine;

public class PlayerBullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    public float speed = 12f; // 탄환 속도
    public float maxDistance = 10f; // 최대 이동 거리
    public int damage = 1; // 보스에게 줄 데미지

    private Vector3 startPosition; // 발사 시작 위치

    void OnEnable()
    {
        // 탄환이 활성화될 때 현재 위치 저장
        startPosition = transform.position;
    }

    void Update()
    {
        // 탄환의 위쪽 방향 기준으로 이동
        transform.Translate(Vector3.up * speed * Time.deltaTime);

        // 시작 위치에서 현재 위치까지의 거리 계산
        float movedDistance = Vector3.Distance(startPosition, transform.position);

        // 최대 거리 이상 이동하면 비활성화
        if (movedDistance >= maxDistance)
        {
            gameObject.SetActive(false);
        }
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        // 보스와 충돌했는지 확인
        if (collision.CompareTag("Boss"))
        {
            // 보스 체력 스크립트 가져오기
            BossHealth bossHealth = collision.GetComponent<BossHealth>();

            // 보스 체력 스크립트가 있다면 데미지 적용
            if (bossHealth != null)
            {
                bossHealth.TakeDamage(damage);
            }

            // 탄환 비활성화
            gameObject.SetActive(false);
        }
    }
}
