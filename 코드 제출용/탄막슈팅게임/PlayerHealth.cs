using UnityEngine;
using System;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    public static event Action<int, int> OnLifeChanged; // HUD가 감시할 플레이어 체력 변경 이벤트
    public static event Action OnPlayerDied; // 플레이어가 죽었을 때 HUD 매니저에 알림
    [Header("Player HP")]
    public int maxHp = 5; // 플레이어 최대 체력

    [Header("Invincible")]
    public float invincibleTime = 1.0f; // 피격 후 무적 시간

    private int currentHp; // 현재 체력

    private bool isInvincible; // 현재 무적 상태 여부

    private float invincibleTimer; // 무적 시간 계산 타이머

    private SpriteRenderer spriteRenderer; // 플레이어 스프라이트 렌더러

    private void Awake()
    {
        // 중복 생성 방지용 싱글톤 처리
        PlayerHealth[] players = UnityEngine.Object.FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None);
        if (players.Length > 1)
        {
            Destroy(gameObject);
            return;
        }
        DontDestroyOnLoad(gameObject);
    }
    void Start()
    {
        // 현재 체력을 최대 체력으로 초기화
        currentHp = maxHp;

        // SpriteRenderer 가져오기
        spriteRenderer = GetComponent<SpriteRenderer>();
        OnLifeChanged?.Invoke(currentHp, maxHp);
    }

    void Update()
    {
        // 무적 상태일 때
        if (isInvincible)
        {
            // 무적 시간 감소
            invincibleTimer -= Time.deltaTime;

            // 깜빡이는 효과
            BlinkEffect();

            // 무적 시간이 끝났다면
            if (invincibleTimer <= 0f)
            {
                // 무적 해제
                isInvincible = false;

                // 스프라이트를 다시 보이게 설정
                spriteRenderer.enabled = true;
            }
        }
    }

    public void TakeDamage(int damage)
    {
        // 이미 무적 상태라면 데미지를 받지 않음
        if (isInvincible)
        {
            return;
        }

        // 체력 감소
        currentHp -= damage;

        // 현재 체력 로그
        Debug.Log("Player HP : " + currentHp);

        // 무적 상태 시작
        isInvincible = true;

        // 무적 타이머 초기화
        invincibleTimer = invincibleTime;

        // 체력이 0 이하라면 사망 처리
        if (currentHp <= 0)
        {
            Die();
            OnPlayerDied?.Invoke();
            gameObject.SetActive(false);
        }

        // UI에 체력 변경 반영
        OnLifeChanged?.Invoke(currentHp, maxHp);

        // 현재 체력 출력
        Debug.Log("Player HP : " + currentHp);
    }

    void BlinkEffect()
    {
        // 일정 속도로 스프라이트 깜빡임
        spriteRenderer.enabled = Mathf.FloorToInt(Time.time * 15) % 2 == 0;
    }

    void Die()
    {
        // 플레이어 사망 로그
        Debug.Log("Player Dead");

        // 플레이어 비활성화
        gameObject.SetActive(false);
    }

    // HUD 매니저가 시작할 때 호출하거나 강제 동기화용으로 사용하는 public 메서드
    public void UpdateAllUI()
    {
        OnLifeChanged?.Invoke(currentHp, maxHp);
    }

    private void OnEnable()
    {
        // 씬 로드 이벤트 구독
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        // 씬 로드 이벤트 해제
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // 새로운 씬이 로드되었을 때 자동으로 실행되는 유니티 콜백 함수
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 타이틀 씬으로 돌아왔다면 플레이어 오브젝트 파괴
        if (scene.name == "TitleScene")
        {
            UnityEngine.Debug.Log("[플레이어] 타이틀 씬으로 돌아왔으므로 오브젝트를 파괴합니다.");
            Destroy(gameObject);
            return;
        }
    }
}