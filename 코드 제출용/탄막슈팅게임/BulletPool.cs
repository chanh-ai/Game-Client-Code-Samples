using System.Collections.Generic;
using UnityEngine;

public class BulletPool : MonoBehaviour
{
    public static BulletPool Instance; // 어디서든 접근 가능한 싱글톤

    [Header("Pool Settings")]
    public GameObject bulletPrefab; // 플레이어 총알 프리팹
    public int poolSize = 30; // 미리 생성할 총알 개수

    private List<GameObject> bulletPool = new List<GameObject>(); // 총알 저장 리스트

    void Awake()
    {
        // 싱글톤 설정
        Instance = this;

        // 게임 시작 시 총알을 미리 생성
        CreateBulletPool();
    }

    void CreateBulletPool()
    {
        // poolSize만큼 총알 생성
        for (int i = 0; i < poolSize; i++)
        {
            // 총알 프리팹 생성
            GameObject bullet = Instantiate(bulletPrefab, transform);

            // 처음에는 비활성화
            bullet.SetActive(false);

            // 생성한 총알을 리스트에 저장
            bulletPool.Add(bullet);
        }
    }

    public GameObject GetBullet()
    {
        // 비활성화된 총알을 찾아서 반환
        for (int i = 0; i < bulletPool.Count; i++)
        {
            if (!bulletPool[i].activeInHierarchy)
            {
                return bulletPool[i];
            }
        }

        // 사용할 수 있는 총알이 없으면 null 반환
        return null;
    }
}