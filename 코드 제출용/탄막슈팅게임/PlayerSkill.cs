using System.Collections.Generic;
using UnityEngine;
using System;
using UnityEngine.SceneManagement;

public class PlayerSkill : MonoBehaviour
{
    [Header("Skill Count")]
    public int maxSkillCount = 30; // 스킬 최대 사용 횟수
    private int currentSkillCount; // 현재 남은 스킬 횟수

    [Header("Skill Bullet")]
    public GameObject skillBulletPrefab; // 스킬 탄환 프리팹
    public int bulletCount = 12; // 원형으로 생성할 탄환 개수

    [Header("Orbit Settings")]
    public float orbitRadius = 1.5f; // 플레이어 주변 회전 반지름
    public float orbitDuration = 1f; // 회전 유지 시간
    public float orbitSpeed = 180f; // 회전 속도

    [Header("Target Settings")]
    public Transform bossTarget; // 공격할 보스 타겟

    public static event Action<int, int> OnBombCountChanged;

    void Start()
    {
        // 시작 시 스킬 횟수를 최댓값으로 설정
        currentSkillCount = maxSkillCount;
        OnBombCountChanged?.Invoke(currentSkillCount, maxSkillCount);
        FindNewBossTarget();
    }

    void Update()
    {
        // X키를 누르면 스킬 사용
        if (Input.GetKeyDown(KeyCode.X))
        {
            UseSkill();
        }
    }
    
    // 보스 씬 전환 시 타겟 재설정 필요
    private void OnEnable()
    {
        // 씬이 로드될 때마다 타겟 보스를 새로 고치기 위해 이벤트 등록
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        // 이벤트 해제
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
    
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 타이틀 화면이 아니라면 새 보스를 찾음
        if (scene.name != "TitleScene")
        {
            FindNewBossTarget();
        }
    }
    
    // 씬 안에서 "Boss" 태그를 가진 새 보스를 찾아 조준하는 전용 함수
    private void FindNewBossTarget()
    {
        GameObject bossObj = GameObject.FindWithTag("Boss");
        if (bossObj != null)
        {
            bossTarget = bossObj.transform;
            Debug.Log($"[PlayerSkill] 새 씬에서 새로운 보스({bossObj.name})를 공격 타겟으로 재설정했습니다.");
        }
        else
        {
            bossTarget = null; // 못 찾았다면 이전 타겟 참조를 비움
            Debug.LogWarning("[PlayerSkill] 새 씬에서 'Boss' 태그를 가진 오브젝트를 찾지 못했습니다.");
        }
    }
    
    void UseSkill()
    {
        // 남은 스킬 횟수가 없으면 사용 불가
        if (currentSkillCount <= 0)
        {
            Debug.Log("남은 스킬이 없습니다.");
            return;
        }

        // 보스 타겟이 없으면 스킬 사용 불가
        if (bossTarget == null)
        {
            Debug.LogError("PlayerSkill: bossTarget이 연결되지 않았습니다.");
            return;
        }

        // 스킬 횟수 감소
        currentSkillCount--;
        OnBombCountChanged?.Invoke(currentSkillCount, maxSkillCount);

        // 현재 남은 스킬 횟수 확인용 로그
        Debug.Log("스킬 사용! 남은 스킬: " + currentSkillCount);

        // 원형 배치 각도 간격 계산
        float angleStep = 360f / bulletCount;

        // 탄환 개수만큼 생성
        for (int i = 0; i < bulletCount; i++)
        {
            // 각 탄환의 시작 각도 계산
            float angle = angleStep * i;

            // 스킬 탄환 생성
            GameObject bulletObject = Instantiate(skillBulletPrefab, transform.position ,Quaternion.Euler(0, 0, 0f));

            // 스킬 탄환 스크립트 가져오기
            SkillBullet skillBullet = bulletObject.GetComponent<SkillBullet>();

            // 스킬 탄환 초기화
            skillBullet.Init(
                player: transform,
                boss: bossTarget,
                startAngle: angle,
                radius: orbitRadius,
                orbitTime: orbitDuration,
                rotateSpeed: orbitSpeed
            );
        }
    }
    
    // 다른 스크립트나 새 씬에서 UI를 강제로 동기화할 때 호출하는 메서드
    public void UpdateBombUI()
    {
        OnBombCountChanged?.Invoke(currentSkillCount, maxSkillCount);
    }
}