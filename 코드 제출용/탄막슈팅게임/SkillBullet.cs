using UnityEngine;

public class SkillBullet : MonoBehaviour
{
    private enum SkillBulletState
    {
        Orbit, // 플레이어 주변 회전 상태
        Homing // 보스에게 유도 발사 상태
    }

    [Header("Attack Settings")]
    public float homingSpeed = 12f; // 보스에게 날아가는 속도
    public int damage = 3; // 보스에게 줄 데미지
    public float lifeTimeAfterHoming = 2f; // 유도 발사 후 최대 생존 시간

    private Transform player; // 회전 중심이 되는 플레이어
    private Transform boss; // 유도 공격 대상 보스

    private float angle; // 현재 회전 각도
    private float orbitRadius; // 회전 반지름
    private float orbitDuration; // 회전 유지 시간
    private float orbitSpeed; // 회전 속도

    private float orbitTimer; // 회전 시간 타이머
    private float homingTimer; // 유도 상태 생존 시간 타이머

    private SkillBulletState state; // 현재 스킬 탄환 상태

    public void Init(
        Transform player,
        Transform boss,
        float startAngle,
        float radius,
        float orbitTime,
        float rotateSpeed)
    {
        // 플레이어 Transform 저장
        this.player = player;

        // 보스 Transform 저장
        this.boss = boss;

        // 시작 각도 저장
        angle = startAngle;

        // 회전 반지름 저장
        orbitRadius = radius;

        // 회전 유지 시간 저장
        orbitDuration = orbitTime;

        // 회전 속도 저장
        orbitSpeed = rotateSpeed;

        // 타이머 초기화
        orbitTimer = 0f;
        homingTimer = 0f;

        // 처음 상태는 플레이어 주변 회전
        state = SkillBulletState.Orbit;

        // 초기 위치 설정
        UpdateOrbitPosition();
    }

    void Update()
    {
        // 현재 상태에 따라 다른 동작 실행
        if (state == SkillBulletState.Orbit)
        {
            OrbitAroundPlayer();
        }
        else if (state == SkillBulletState.Homing)
        {
            MoveToBoss();
        }
    }

    void OrbitAroundPlayer()
    {
        // 플레이어가 없으면 탄환 제거
        if (player == null)
        {
            Destroy(gameObject);
            return;
        }

        // 회전 시간 증가
        orbitTimer += Time.deltaTime;

        // 각도 증가
        angle += orbitSpeed * Time.deltaTime;

        // 플레이어 주변 위치 갱신
        UpdateOrbitPosition();

        // 회전 시간이 끝나면 보스 추적 상태로 변경
        if (orbitTimer >= orbitDuration)
        {
            state = SkillBulletState.Homing;
        }
    }

    void UpdateOrbitPosition()
    {
        // 각도를 라디안으로 변환
        float rad = angle * Mathf.Deg2Rad;

        // 원형 위치 계산
        Vector3 offset = new Vector3(
            Mathf.Cos(rad),
            Mathf.Sin(rad),
            0f
        ) * orbitRadius;

        // 플레이어 주변 위치로 이동
        transform.position = player.position + offset;
    }

    void MoveToBoss()
    {
        // 보스가 없으면 탄환 제거
        if (boss == null)
        {
            Destroy(gameObject);
            return;
        }

        // 유도 상태 생존 시간 증가
        homingTimer += Time.deltaTime;

        // 보스 방향 계산
        Vector3 direction = (boss.position - transform.position).normalized;

        // 보스 방향으로 이동
        transform.position += direction * homingSpeed * Time.deltaTime;

        // 탄환이 이동 방향을 바라보게 회전
        float angleZ = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angleZ);

        // 너무 오래 살아있으면 제거
        if (homingTimer >= lifeTimeAfterHoming)
        {
            Destroy(gameObject);
        }
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        // 보스 탄환과 충돌하면 보스 탄환 상쇄
        if (collision.GetComponent<BossBulletBase>() != null)
        {
            // 보스 탄환 제거
            if(!collision.CompareTag("BossBeam"))
                collision.gameObject.SetActive(false);

            // 스킬 탄환은 사라지지 않음
            return;
        }

        // 보스와 충돌했는지 확인
        if (collision.CompareTag("Boss"))
        {
            // 보스 체력 스크립트 가져오기
            BossHealth bossHealth = collision.GetComponent<BossHealth>();

            // 보스 체력 스크립트가 있으면 데미지 적용
            if (bossHealth != null)
            {
                bossHealth.TakeDamage(damage);
            }

            // 보스에게 맞은 스킬 탄환 제거
            Destroy(gameObject);
        }
    }
}
