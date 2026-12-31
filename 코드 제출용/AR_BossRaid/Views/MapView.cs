using ProjectD.Mapping;
using ProjectD.Services.GPS;
using System.Collections.Generic;
using UnityEngine;
using System.Collections;

namespace ProjectD.Views
{
    public class MapView : MonoBehaviour
    {
        [SerializeField] MapController _mapController;
        [SerializeField] GPSLocationService _gps;
        [SerializeField] Transform _markersParent;
        [SerializeField] BossMarker _markerPrefab;

        [SerializeField] MapLocation _mapLocalMapOrigin;           // 기준 경위도 (GPS 서비스의 mapOrigin과 동일 사용 권장)
        [SerializeField] int _mapZoom = 15;           // 맵 줌 (GoogleMapTile과 동일)

        readonly Dictionary<int, BossMarker> _markers = new();

        IEnumerator C_Start()
        {
            // GPS 준비 대기
            yield return new WaitUntil(() => _gps != null && _gps.isReady);

            // 기본 값 동기화(선택)
            _mapLocalMapOrigin = _gps.mapOrigin;
            _mapZoom = _gps.mapTileZoomLevel;
        }

        private void Start()
        {
            StartCoroutine(C_Start());            
            _mapController.SubscribeNearbyBossesStream();
        }

        private void Update()
        {
            _mapController.SetLocation(_mapLocalMapOrigin.latitude, _mapLocalMapOrigin.longitude);
        }

        void OnEnable() => _mapController.OnNearbyBossesUpdated += HandleUpdated;
        void OnDisable() => _mapController.OnNearbyBossesUpdated -= HandleUpdated;

        void HandleUpdated(IReadOnlyDictionary<int, LocalBoss> bosses)
        {
            Debug.Log("HandleUpdated 메서드 진입");
            var alive = new HashSet<int>();

            foreach (var kv in bosses)
            {
                var b = kv.Value;
                if (!b.IsAlive) continue; // 필요 시 despawn 체크 추가
                alive.Add(b.BossId);

                if (!_markers.TryGetValue(b.BossId, out var marker) || marker == null)
                {
                    Debug.Log("보스가 생성되었습니다.");
                    marker = Instantiate(_markerPrefab, _markersParent);
                    _markers[b.BossId] = marker;
                }

                marker.SetData(b.Name, b.CurrentHp, b.MaxHp); // 예시

                float x = (float)GoogleMapUtils.LonToUnityX(b.Longitude, _mapLocalMapOrigin.longitude, _mapZoom);
                float z = (float)GoogleMapUtils.LatToUnityY(b.Latitude, _mapLocalMapOrigin.latitude, _mapZoom);
                marker.transform.position = new Vector3(x, 0.05f, z);
            }

            // 사라진 마커 정리
            var toRemove = new List<int>();
            foreach (var id in _markers.Keys)
            {
                if (!alive.Contains(id))
                {
                    Destroy(_markers[id].gameObject);
                    toRemove.Add(id);
                }
            }
            foreach (var id in toRemove) _markers.Remove(id);
        }
    }
}
