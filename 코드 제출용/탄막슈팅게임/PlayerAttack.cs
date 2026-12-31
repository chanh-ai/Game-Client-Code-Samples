using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    [Header("Attack Settings")]
    public float attackDelay = 0.15f; // 총알 발사 간격

    [Header("Fire Point")]
    public Transform firePoint; // 총알이 나갈 위치

    private float attackTimer; // 공격 딜레이 계산용 타이머

    void Update()
    {
        // 매 프레임 공격 타이머 감소
        attackTimer -= Time.deltaTime;

        // Z키를 누르고 있고 공격 딜레이가 끝났다면 공격 실행
        if (Input.GetKey(KeyCode.Z) && attackTimer <= 0f)
        {
            // 총알 발사
            Fire();

            // 공격 딜레이 초기화
            attackTimer = attackDelay;
        }
    }

    void Fire()
    {
        // 풀에서 사용 가능한 총알을 가져옴
        GameObject bullet = BulletPool.Instance.GetBullet();

        // 총알이 없으면 발사하지 않음
        if (bullet == null)
        {
            return;
        }

        // 총알 위치를 발사 위치로 설정
        bullet.transform.position = firePoint.position;

        // 총알 회전값 초기화
        bullet.transform.rotation = Quaternion.identity;

        // 총알 활성화
        bullet.SetActive(true);
    }
}