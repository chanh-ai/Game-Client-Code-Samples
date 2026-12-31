using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine.UI;
using ProjectD.Services.GPS;
using ProjectD.Mapping;
using Game.Boss;
using System;
using Niantic.Lightship.AR.WorldPositioning;
using UnityEngine.XR.ARFoundation;
using Niantic.Lightship.AR.XRSubsystems;
using Niantic.Lightship.AR.Semantics;
using UnityEngine.SceneManagement;

public class BossView : MonoBehaviour
{
    [SerializeField] private BossController _bossController;

    [Header("Objects - Map")]
    [SerializeField] GameObject _mapObjects;
    [SerializeField] Button _joinButton;
    [SerializeField] Button _goToTiltleButton;

    [Header("Objects - BossBattle")]
    [SerializeField] GameObject _battleObjects;
    [SerializeField] Button _attackButton;
    [SerializeField] Slider _bossHpSlider;
    [SerializeField] Button _leaveButton;
    [SerializeField] Toggle _occulusionToggle;

    [Header("Canvas - BattleResult")]
    [SerializeField] Canvas _battleResultCanvas;
    [SerializeField] Button _closeResultButton;
    [SerializeField] TMP_Text _bossNameText;
    [SerializeField] TMP_Text _rankingText;
    [SerializeField] TMP_Text _totalDamgeText;

    [Header("Map")]
    [SerializeField] GPSLocationService _gps;
    [SerializeField] Transform _markersParent;
    [SerializeField] List<BossMarker> _markerPrefab;
    readonly Dictionary<int, BossMarker> _markers = new();

    [Header("Boss")]
    [SerializeField] List<GameObject> _bossPrefab;
    [SerializeField] LayerMask _bossMask;
    [SerializeField] ParticleSystem _shootEffect;
    private ParticleSystem[] _shootEffects;
    private ParticleSystem[] _hitEffects;
    private LocalBoss _joinableBoss = null;
    Boss _joinedBossComponent = null;

    [Header("AR Settings")]
    [SerializeField] ARSession _session; 
    [SerializeField] ARCameraManager _cameraManager;
    [SerializeField] Camera _arCamera;
    private GameObject _instatiateObject = null;

    [Header("Alert Message")]
    [SerializeField] Canvas _alertCanvas;
    private AROcclusionManager _occulusionManager;

    // 전투 중 상태 추적
    private bool _isInBattle = false;
    private int _battleBossId = -1;

    // 지구 반지름
    private const float _earthRadius = 6371000; // 미터

    // 테스트용 임시 공격력
    private int _playerDamage = 1000;

    // 보스가 생성될 플레이어로부터의 거리
    private float _bossDistance = 100;

    [Header("Bullet")]
    [SerializeField] Button _refillBulletButton;
    [SerializeField] TMP_Text _bulletCount;
    private int _maxBullet = 10;
    private int _curentBullet = 10;


    IEnumerator Start()
    {
        SoundManager.instance.PlayBGM(BGM.InGame);
        // GPS 준비 대기
        yield return new WaitUntil(() => _gps != null && _gps.isReady);

        _bossController.SetLocation(_gps.latitude, _gps.longitude);

        _mapObjects.SetActive(true);
        _battleObjects.SetActive(false);

        _shootEffects = _shootEffect.GetComponentsInChildren<ParticleSystem>();    
        _occulusionManager = _arCamera.GetComponent<AROcclusionManager>();
    }

    private void Update()
    {
        _bossController.SetLocation(_gps.latitude, _gps.longitude);
        CheckJoinableBoss();
    }

    private void OnEnable()
    {
        _joinButton.onClick.AddListener(OnJoinBattleButtonClicked);
        _attackButton.onClick.AddListener(OnAttackButtonClicked);
        _leaveButton.onClick.AddListener(OnLeaveButtonClicked);
        _closeResultButton.onClick.AddListener(OnCloseResultButtonClicked);
        _refillBulletButton.onClick.AddListener(OnRefillBulletButtonClicked);
        _goToTiltleButton.onClick.AddListener(OnGoToTitleButtonClicked);
        _occulusionToggle.onValueChanged.AddListener(OnOcculusionButtonClicked);

        _bossController.OnNearbyBossesUpdated += UpdateBossMarker;
        _bossController.OnBossStateChanged += UpdateBossStatusUI;
        _bossController.OnBossDead += BossDeadAction;
        _bossController.OnBattleResultReceived += OnBattleResultReceivedAsync;
    }

    private void OnDisable()
    {
        _joinButton.onClick.RemoveListener(OnJoinBattleButtonClicked);
        _attackButton.onClick.RemoveListener(OnAttackButtonClicked);
        _leaveButton.onClick.RemoveListener(OnLeaveButtonClicked);
        _closeResultButton.onClick.RemoveListener(OnCloseResultButtonClicked);
        _refillBulletButton.onClick.RemoveListener(OnRefillBulletButtonClicked);
        _goToTiltleButton.onClick.RemoveListener(OnGoToTitleButtonClicked);
        _occulusionToggle.onValueChanged.RemoveListener(OnOcculusionButtonClicked);

        _bossController.OnNearbyBossesUpdated -= UpdateBossMarker;
        _bossController.OnBossStateChanged -= UpdateBossStatusUI;
        _bossController.OnBossDead -= BossDeadAction;
        _bossController.OnBattleResultReceived -= OnBattleResultReceivedAsync;
    }

    // 전투 결과 자동 알림 처리
    private void OnBattleResultReceivedAsync(BattleResultNotification notification)
    {

        Debug.Log($"[AutoResult] Received battle result for boss {notification.BossName}");

        // 현재 전투 중인 보스의 결과인 경우
        if (_isInBattle && _battleBossId == notification.BossId)
        {
            // 이미 보스가 죽어서 결과를 표시한 경우는 중복 표시하지 않음
            if (_battleResultCanvas.enabled)
            {
                Debug.Log("[AutoResult] Result already displayed, skipping");
                return;
            }
        }

        // 결과 UI 표시
        ShowBattleResult(notification);
    }

    // 전투 결과 표시 메서드 (공통화)
    private async void ShowBattleResult(BattleResultNotification notification)
    {
        await Awaitable.MainThreadAsync();

        _battleResultCanvas.enabled = true;
        _bossNameText.text = notification.BossName;
        _rankingText.text = notification.ClientRank.ToString();
        _totalDamgeText.text = notification.DamageDealt.ToString();

        Debug.Log($"[BattleResult] Boss: {notification.BossName}, Rank: {notification.ClientRank}, Damage: {notification.DamageDealt}");
    }

    // 기존 결과 표시 방식 (BattleResultResponse용)
    private async void ShowBattleResult(BattleResultResponse response, string bossName)
    {
        await Awaitable.MainThreadAsync();

        _battleResultCanvas.enabled = true;
        _bossNameText.text = bossName;
        _rankingText.text = response.ClientRank.ToString();
        _totalDamgeText.text = response.DamageDealt.ToString();

        Debug.Log($"[BattleResult] Boss: {bossName}, Rank: {response.ClientRank}, Damage: {response.DamageDealt}");
    }        

    private void OnGoToTitleButtonClicked()
    {
        SoundManager.instance.StopBGM();
        SceneManager.LoadScene("Title");
    }

    private async void UpdateBossMarker(IReadOnlyDictionary<int, LocalBoss> bosses)
    {
        await Awaitable.MainThreadAsync();

        foreach (var kv in bosses)
        {
            var b = kv.Value;
            if (!b.IsAlive)
            {
                // 죽은 보스인데 마커가 남아있으면 제거
                if (_markers.TryGetValue(b.BossId, out var deadMarker))
                {
                    Destroy(deadMarker.gameObject);
                    _markers.Remove(b.BossId);
                }
                continue;
            }

            if (!_markers.TryGetValue(b.BossId, out var marker) || marker == null)
            {
                if (b.BossId > _markerPrefab.Count)
                {
                    marker = Instantiate(_markerPrefab[1], _markersParent); // 마커 프리팹 등록 안되어있으면 2번 : Lizard 고정
                    _markers[b.BossId] = marker;
                }
                else
                {
                    marker = Instantiate(_markerPrefab[b.BossId - 1], _markersParent);
                    _markers[b.BossId] = marker;
                }
            }

            marker.SetData(b.Name, b.CurrentHp, b.MaxHp); // 예시

            float x = (float)GoogleMapUtils.LonToUnityX(b.Longitude, _gps.mapOrigin.longitude, _gps.mapTileZoomLevel);
            float z = (float)GoogleMapUtils.LatToUnityY(b.Latitude, _gps.mapOrigin.latitude, _gps.mapTileZoomLevel);
            marker.transform.position = new Vector3(x, 0.05f, z);
        }
    }

    private void CheckJoinableBoss()
    {

        _joinableBoss = _bossController.GetClosestAliveBossWithinJoinRange(_gps.latitude, _gps.longitude);

        if (_joinableBoss != null)
        {            
            _joinButton.interactable = true;
        }
        else
        {            
            _joinButton.interactable = false;
        }
    }

    private async void OnJoinBattleButtonClicked()
    {
        if (_joinableBoss == null)
            return;
        
        var success = await _bossController.JoinBossBattle(_joinableBoss.BossId);

        if (success)
        {
            // 전투 상태 설정
            _isInBattle = true;
            _battleBossId = _joinableBoss.BossId;

            _mapObjects.SetActive(false);
            _battleObjects.SetActive(true);

            StartCoroutine(WaitForARSessionAndSetBoss(_joinableBoss.BossId));

            _bossHpSlider.maxValue = _bossController.CurrentBoss.MaxHp;
            _bossHpSlider.value = _bossController.CurrentBoss.CurrentHp;
        }
        else
        {
            Debug.Log("fail to join battle");
        }
    }

    private IEnumerator WaitForARSessionAndSetBoss(int bossId)
    {
        _alertCanvas.enabled = true;

#if UNITY_EDITOR
        // 에디터에서는 AR 건너뛰기
        Debug.Log("에디터에서 실행 - AR 건너뛰기");
        yield return new WaitForSeconds(1f); // 약간의 대기
        _alertCanvas.enabled = false;
        _battleObjects.SetActive(true);
        _bossHpSlider.maxValue = _bossController.CurrentBoss.MaxHp;
        _bossHpSlider.value = _bossController.CurrentBoss.CurrentHp;
        InstantiateBoss(bossId);
        SoundManager.instance.PlaySFX(SFX.roaring);

        yield break;
#endif

        yield return new WaitUntil(() => ARSession.state == ARSessionState.SessionTracking);
        Debug.Log("ARSession 안정화 됨");

        _alertCanvas.enabled = false;
        InstantiateBoss(bossId);
        SoundManager.instance.PlaySFX(SFX.roaring);
    }

    private void InstantiateBoss(int bossId)
    {
        //var z = (_joinableBoss.Latitude - _gps.latitude) * 111000;
        //var x = (_joinableBoss.Longitude - _gps.longitude) * 111000;
        //var bossPos = _arCamera.transform.position + new Vector3((float)x, 0, (float)z);
        var bossPos = GeoToUnityPosition(_gps.latitude, _gps.longitude, _joinableBoss.Latitude, _joinableBoss.Longitude);

        GameObject inst;
        if (bossId > _bossPrefab.Count)
        {
            inst = Instantiate(_bossPrefab[1]); // 보스 프리팹 등록 안되어있으면 1번 : Lizard 고정
        }
        else
        {
            inst = Instantiate(_bossPrefab[bossId - 1]);
        }

        inst.transform.position = bossPos;
        _instatiateObject = inst;
        var refs = inst.GetComponent<BossArPlace>();
        if (refs == null)
        {
            Debug.LogError("BossPrefabRefs not found on prefab.");
            return;
        }

        _hitEffects = refs.hitEffects;
        _joinedBossComponent = refs.boss;
    }

    // 보스가 존재하는 실제 좌표를 반환하는 메서드
    // 1번째로 적용했던 방법이지만 플레이어와 보스가 너무 가까운 좌표에 있을 때 연출이 어색하여 이 메서드 안씀
    private Vector3 AccurateGeoToUnityPosition(double userLat, double userLon, double targetLat, double targetLon)
    {
        double dLat = Mathf.Deg2Rad * (targetLat - userLat);
        double dLon = Mathf.Deg2Rad * (targetLon - userLon);

        double meanLat = Mathf.Deg2Rad * ((userLat + targetLat) / 2.0);

        double x = _earthRadius * dLon * Mathf.Cos((float)meanLat);
        float y = _arCamera.transform.position.y;
        double z = _earthRadius * dLat;
        return new Vector3((float)x, y - 1f, (float)z);
    }

    // 가장 단순하게 보스 위치를 설정 (지구 반지름을 고려하지 않은 방향 + 거리)
    // 3번째로 적용한 방식으로 현재 사용중인 메서드
    private Vector3 GeoToUnityPosition(double userLat, double userLon, double targetLat, double targetLon)
    {
        var z = (targetLat - userLat) * 111000;
        var x = (targetLon - userLat) * 111000;
        var direction = new Vector3((float)x, 0, (float)z).normalized;

        return direction * _bossDistance + new Vector3(0, -10, 0);
    }

    // 보스가 존재하는 방향만 반영하고 거리는 정해진 거리(_bossDistance)의 좌표를 반환하는 메서드
    // 2번째로 적용했던 방법이지만 보슷 생성 방향이 이상해서 안씀
    public Vector3 GetSpawnPosition(double lat1, double lon1, double lat2, double lon2)
    {
        Vector3 p1 = LatLonToXYZ(lat1, lon1);
        Vector3 p2 = LatLonToXYZ(lat2, lon2);

        // 두 지점의 벡터 차이
        Vector3 direction = p2 - p1;

        // 법선 벡터 (시작점의 위쪽 방향)
        Vector3 normal = p1.normalized;

        // 방향 벡터를 지표면에 투영 (법선 벡터를 기준으로)
        Vector3 surfaceDirection = Vector3.ProjectOnPlane(direction, normal).normalized;

        return surfaceDirection * _bossDistance;
    }

    Vector3 LatLonToXYZ(double lat, double lon)
    {
        double latRad = Mathf.Deg2Rad * lat;
        double lonRad = Mathf.Deg2Rad * lon;

        float x = _earthRadius * Mathf.Cos((float)latRad) * Mathf.Cos((float)lonRad);
        //float y = _earthRadius * Mathf.Sin((float)latRad);
        float z = _earthRadius * Mathf.Cos((float)latRad) * Mathf.Sin((float)lonRad);

        return new Vector3(x, 0, z); // 높이는 0으로 고정
    }    

    private void OnRefillBulletButtonClicked()
    {
        if (_curentBullet >= _maxBullet)
            return;
        SoundManager.instance.PlaySFX(SFX.reloading);
        _curentBullet = _maxBullet;
        _bulletCount.text = $"{_curentBullet} / {_maxBullet}";
    }

    private async void OnAttackButtonClicked()
    {
        if (_curentBullet <= 0)
            return;

        SoundManager.instance.PlaySFX(SFX.shoot);

        foreach (var ps in _shootEffects)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play();
        }

        Ray ray = _arCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0)); // 화면 정중앙

        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, _bossMask)) // 1000m까지 거리 제한
        {
            if (hit.collider.gameObject.layer == LayerMask.NameToLayer("Boss"))
            {
                // 보스에 맞췄을 때만 공격 요청
                bool success = await _bossController.AttackBoss(_playerDamage);

                if (success)
                {
                    Debug.Log("Boss hit! Attack successful.");
                    foreach (var ps in _hitEffects)
                    {
                        ps.transform.position = hit.transform.position;

                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        ps.Play();
                    }
                }
                else
                {
                    Debug.Log("Attack request failed on server.");
                }
            }
            else
            {
                Debug.Log("Hit something, but not the boss.");
                // TODO: 실패 연출 (튕기는 이펙트 등)
            }
        }
        else
        {
            Debug.Log("Missed. Nothing hit.");


            // TODO: 빈 공간을 쐈을 때 연출
        }

        _curentBullet--;
        _bulletCount.text = $"{_curentBullet} / {_maxBullet}";
        
    }



    private async void UpdateBossStatusUI(BossStatusUpdate newState)
    {
        await Awaitable.MainThreadAsync();
        
        _bossHpSlider.value = newState.BossCurrentHp;
    }

    private async void BossDeadAction()
    {
        await Awaitable.MainThreadAsync();

        SoundManager.instance.PlaySFX(SFX.explosion);

        // 보스 죽는 연출
        if (_joinedBossComponent != null)
        {
            _joinedBossComponent?.PlayDieAnimation();
            _joinedBossComponent = null;
        }

        // 현재 전투 중인 보스가 죽었을 때만 직접 결과 조회
        // (자동 알림이 오지 않을 경우를 대비한 백업)
        if (_isInBattle)
        {
            // 잠시 대기 후 결과 조회 (자동 알림이 먼저 오도록)
            await Awaitable.WaitForSecondsAsync(1.0f);

            // 아직 결과 창이 표시되지 않았으면 직접 조회
            if (!_battleResultCanvas.enabled)
            {
                var result = await _bossController.GetBattleResult();

                if (result != null && result.ClientRank > 0)
                {
                    string bossName = _bossController.CurrentBoss?.Name ?? "Unknown Boss";
                    ShowBattleResult(result, bossName);
                }
            }
        }

        // 전투 상태 초기화
        _isInBattle = false;
        _battleBossId = -1;
    }

    private void OnOcculusionButtonClicked(bool value)
    {
        _occulusionManager.enabled = !value;
    }

    private void OnCloseResultButtonClicked()
    {
        _battleResultCanvas.enabled = false;

        if (_instatiateObject != null)
        {
            Destroy(_instatiateObject);
            _instatiateObject = null;
        }

        // 전투 종료 후 맵으로 돌아가기 (현재 전투 중이 아닌 경우에만)
        if (!_isInBattle)
        {
            _mapObjects.SetActive(true);
            _battleObjects.SetActive(false);
        }
    }

    private async void OnLeaveButtonClicked()
    {
        var success = await _bossController.LeaveBossBattle();

        if (success)
        {
            // 전투 상태 초기화
            _isInBattle = false;
            _battleBossId = -1;

            Destroy(_instatiateObject);
            _instatiateObject = null;
            _mapObjects.SetActive(true);
            _battleObjects.SetActive(false);
        }
        else
        {
            // 전투 떠나기 실패
        }
    }
}
