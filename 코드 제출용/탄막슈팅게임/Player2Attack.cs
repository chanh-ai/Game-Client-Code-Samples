using UnityEngine;

public class Player2Attack : MonoBehaviour
{
    [Header("Attack Settings")]
    public float attackDelay = 0.2f; // 공격 간격
    public int bulletCount = 5; // 한 번에 발사할 탄환 개수
    public float spreadAngle = 45f; // 전체 탄 퍼짐 각도

    [Header("Fire Point")]
    public Transform firePoint; // 탄환 발사 위치

    private float attackTimer; // 공격 딜레이 타이머

    void Update()
    {
        // 공격 딜레이 시간 감소
        attackTimer -= Time.deltaTime;

        // Z키를 누르고 있고 공격 딜레이가 끝났다면 공격 실행
        if (Input.GetKey(KeyCode.Z) && attackTimer <= 0f)
        {
            // 산탄 공격 실행
            FireSpread();

            // 공격 딜레이 초기화
            attackTimer = attackDelay;
        }
    }

    void FireSpread()
    {
        // 탄환이 1개라면 정면으로만 발사
        if (bulletCount <= 1)
        {
            FireBullet(0f);
            return;
        }

        // 가장 왼쪽 탄환의 각도
        float startAngle = -spreadAngle / 2f;

        // 탄환 사이의 각도 간격
        float angleStep = spreadAngle / (bulletCount - 1);

        // 탄환 개수만큼 반복해서 발사
        for (int i = 0; i < bulletCount; i++)
        {
            // 현재 탄환의 각도 계산
            float angle = startAngle + angleStep * i;

            // 해당 각도로 탄환 발사
            FireBullet(angle);
        }
    }

    void FireBullet(float angle)
    {
        // 탄환 풀에서 사용 가능한 탄환 가져오기
        GameObject bullet = BulletPool.Instance.GetBullet();

        // 사용 가능한 탄환이 없으면 발사하지 않음
        if (bullet == null)
        {
            return;
        }

        // 탄환 위치를 발사 위치로 설정
        bullet.transform.position = firePoint.position;

        // 플레이어의 위쪽 방향 기준으로 angle만큼 회전시킴
        bullet.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // 탄환 활성화
        bullet.SetActive(true);
    }
}
