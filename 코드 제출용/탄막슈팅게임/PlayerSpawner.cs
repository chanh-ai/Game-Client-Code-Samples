using UnityEngine;

public class PlayerSpawner : MonoBehaviour
{
    [Header("Player Prefabs")]
    // Element 0: Player_1 프리팹, Element 1: Player_2 프리팹 등록
    public GameObject[] playerPrefabs; 

    private void Awake()
    {
        // 타이틀에서 선택한 캐릭터 인덱스 가져오기 (기본값 0)
        int selectedIndex = PlayerPrefs.GetInt("SelectedCharacter", 0);

        Debug.Log($"불러온 캐릭터 인덱스 번호: {selectedIndex}"); // 디버그 로그
        // 배열 범위 내에 있는지 안전하게 체크
        if (selectedIndex >= 0 && selectedIndex < playerPrefabs.Length)
        {
            // (x: 0, y: -3, z: 0) 고정 위치 설정
            Vector3 spawnPosition = new Vector3(0f, -3f, 0f);
            
            // 회전 없이 생성
            GameObject spawnedPlayer = Instantiate(playerPrefabs[selectedIndex], spawnPosition, Quaternion.identity);
            
            Debug.Log($"[Spawner] {spawnedPlayer.name} 태그(Player) 오브젝트가 생성되었습니다.");
        }
    }
}