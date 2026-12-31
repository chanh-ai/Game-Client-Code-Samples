using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement; // 씬 전환 감지를 위해 필요

public class Player2Skill : MonoBehaviour
{
    [Header("Skill Settings")]
    public int maxSkillCount = 3; 

    [Header("Bomb Settings")]
    public GameObject bombPrefab; 
    public Transform firePoint; 

    private int currentSkillCount; 

    [Header("Target Settings")]
    public Transform bossTarget; // 인스펙터 확인 및 FindNewBossTarget 연동용 보스 타겟

    // HUD의 폭탄 아이콘이 감시할 이벤트
    public static event Action<int, int> OnBombCountChanged;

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

    void Start()
    {
        currentSkillCount = maxSkillCount;
        
        // 생성 직후 현재 폭탄 개수를 HUD에 알려 UI를 동기화
        OnBombCountChanged?.Invoke(currentSkillCount, maxSkillCount);
        
        // 첫 씬 시작 시 보스 검색
        FindNewBossTarget();
    }

    // 씬이 전환되면 유니티가 자동으로 호출하는 함수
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
            Debug.Log($"[Player2Skill] 새 씬에서 새로운 보스({bossObj.name})를 공격 타겟으로 재설정했습니다.");
        }
        else
        {
            bossTarget = null; // 못 찾았다면 이전 타겟 참조를 비움
            Debug.LogWarning("[Player2Skill] 새 씬에서 'Boss' 태그를 가진 오브젝트를 찾지 못했습니다.");
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.X))
        {
            UseSkill();
        }
    }

    void UseSkill()
    {
        if (currentSkillCount <= 0)
        {
            Debug.Log("남은 스킬이 없습니다.");
            return;
        }

        // 스킬을 쓰기 직전에 씬에서 보스를 다시 한 번 찾음
        if (bossTarget == null)
        {
            FindNewBossTarget();
        }

        // 스킬 횟수 감소 및 UI 동기화 방송
        currentSkillCount--;
        OnBombCountChanged?.Invoke(currentSkillCount, maxSkillCount);

        // 폭탄 생성
        if (bombPrefab != null && firePoint != null)
        {
            Instantiate(
                bombPrefab,
                firePoint.position,
                firePoint.rotation);
        }
        else
        {
            Debug.LogError("[Player2Skill] bombPrefab 또는 firePoint가 인스펙터에서 할당되지 않았습니다!");
        }
    }

    // HUD 매니저가 시작할 때 UI를 강제로 갱신할 수 있는 메서드
    public void UpdateBombUI()
    {
        OnBombCountChanged?.Invoke(currentSkillCount, maxSkillCount);
    }
}