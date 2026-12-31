# Game Client Code Samples

게임 클라이언트 개발자 지원자 정찬혁의 코드 예제입니다.

프로젝트에서 담당한 주요 기능과 관련된 소스 코드를 선별하여 정리했습니다.

## 프로젝트 개요

| 프로젝트 | 언어 | 주요 구현 기능 |
|---|---|---|
| Text RPG | C/C++ | 전투 화면, 전투 UI, 캐릭터 애니메이션 |
| Isaac-Like | C# | 랜덤 맵 생성, BFS 탐색, 방 이동, 미니맵 |
| 2D Shooting | C# | 공격 패턴, 폭탄 시스템, 오브젝트 풀링 |
| AR Boss Raid | C# | 지도 타일 캐싱, API 요청 제한, GPS 좌표 변환 |
| AR Interior | C# | OpenCV 인페인팅, AR 가구 배치 및 조작 |

## 프로젝트별 핵심 코드

### 1. Isaac-Like

- 2차원 배열 기반 랜덤 맵 생성
- BFS 알고리즘을 활용한 보스 방 탐색
- 방 종류별 생성 조건 및 연결 관계 관리
- 방 이동, 출입문 상태 및 미니맵 구현

| 핵심 코드 | 주요 기능 |
|---|---|
| [MapGenerator.cs](./코드%20제출용/아이작%20모작/MapGenerator.cs) | 랜덤 맵 생성 및 BFS 탐색 |
| [RoomController.cs](./코드%20제출용/아이작%20모작/RoomController.cs) | 방 이동, 미니맵 및 방 상태 관리 |
| [Door.cs](./코드%20제출용/아이작%20모작/Door.cs) | 출입문 및 방 이동 처리 |

### 2. 2D Shooting

- 플레이어별 공격 패턴 구현
- 오브젝트 풀링을 활용한 탄환 재사용
- 회전형 및 유도형 스킬 탄환 구현
- 폭탄 및 피격 시스템 구현

| 핵심 코드 | 주요 기능 |
|---|---|
| [BulletPool.cs](./코드%20제출용/탄막슈팅게임/BulletPool.cs) | 오브젝트 풀링 기반 탄환 관리 |
| [Player2Attack.cs](./코드%20제출용/탄막슈팅게임/Player2Attack.cs) | 발사 각도를 활용한 확산형 공격 |
| [SkillBullet.cs](./코드%20제출용/탄막슈팅게임/SkillBullet.cs) | 회전형 및 유도형 탄환 제어 |
| [BombBullet.cs](./코드%20제출용/탄막슈팅게임/BombBullet.cs) | 폭탄 범위 판정 및 적 탄환 제거 |

### 3. AR Boss Raid

- 지도 타일 캐싱을 통한 중복 다운로드 방지
- API 요청 빈도 제한 및 쿨타임 적용
- GPS 좌표와 Unity 좌표 간 변환
- 지도 위 보스 마커 표시

| 핵심 코드 | 주요 기능 |
|---|---|
| [GoogleMapTile.cs](./코드%20제출용/AR_BossRaid/Mapping/GoogleMapTile.cs) | 지도 타일 갱신 및 요청 빈도 제한 |
| [GoogleMapTileCache.cs](./코드%20제출용/AR_BossRaid/Services/GoogleMap/GoogleMapTileCache.cs) | 로컬 파일 기반 지도 타일 캐싱 |
| [GoogleMapUtils.cs](./코드%20제출용/AR_BossRaid/Mapping/GoogleMapUtils.cs) | GPS 및 Unity 좌표 변환 |
| [BossMarker.cs](./코드%20제출용/AR_BossRaid/Views/BossMarker.cs) | 보스 마커 관리 |

### 4. AR Interior

- 사용자 지정 영역의 마스크 생성
- OpenCV 인페인팅 알고리즘을 활용한 배경 복원
- ROI 기반 영상 처리 범위 축소
- AR Raycast 기반 가구 배치, 이동 및 회전

| 핵심 코드 | 주요 기능 |
|---|---|
| [ARInpaintEraser.cs](./코드%20제출용/AR_인테리어앱/ARInpaintEraser.cs) | 마스크 영역 추출, 인페인팅 및 복원 이미지 배치 |
| [ARPlacementManager.cs](./코드%20제출용/AR_인테리어앱/ARPlacementManager.cs) | AR 가구 배치, 선택, 이동 및 회전 |

### 5. Text RPG

- 콘솔 기반 일반 전투 및 보스 전투 화면 구성
- 플레이어 및 적 캐릭터 스탯 UI 구현
- 다차원 배열 기반 전투 애니메이션 구현
- Windows API를 활용한 콘솔 화면 제어

| 핵심 코드 | 주요 기능 |
|---|---|
| [animation.cpp](./코드%20제출용/Text%20RPG/animation.cpp) | 공격, 피격, 스킬 및 사망 애니메이션 |
| [displaymap.cpp](./코드%20제출용/Text%20RPG/displaymap.cpp) | 전투 화면 및 캐릭터 스탯 UI 출력 |
| [initmap.cpp](./코드%20제출용/Text%20RPG/initmap.cpp) | 2차원 배열 기반 맵 및 전투 화면 초기화 |

---

본 저장소는 전체 프로젝트의 실행을 위한 저장소가 아닌,
주요 구현 코드의 열람을 위한 코드 예제 저장소입니다.
일부 공통 의존 코드를 포함하고 있습니다.
