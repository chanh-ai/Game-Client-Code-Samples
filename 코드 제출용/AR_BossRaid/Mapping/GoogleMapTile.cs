using ProjectD.Services.GoogleMap;
using ProjectD.Services.GPS;
using UnityEngine;
using System.Collections;
using System;

namespace ProjectD.Mapping
{
    public class GoogleMapTile : MonoBehaviour
    {
        [Header("Map Settings")]
        [Tooltip("줌 레벨")]
        [Range(1, 20)]
        public int zoomLevel = 15;

        [Tooltip("맵 텍스쳐 사이즈")]
        [Range(64, 1024)]
        public int size = 640;

        [Tooltip("월드 맵 원점")]
        public MapLocation worldCenterLocation;

        [Header("Tile Settings")]
        [Tooltip("타일링을 위한 오프셋")]
        public Vector2Int tileOffset;

        [Tooltip("오프셋 적용한 맵의 중심 위치")]
        public MapLocation tileCenterLocation;

        [Header("Map Services")]
        public GoogleStaticMapService googleStaticMapService;

        [Header("GPS Services")]
        public GPSLocationService gpsLocationService;

        private Renderer _renderer;


        private float _timeLimit = 0.3f;
        private int _burstThreshold = 2;
        private float _coolTime = 10f;

        private bool _isFirstRequest = true;
        private bool _coolingDown = false;

        private float _windowStart = -1f;
        private int _callsInWindow = 0;



        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
        }

        public void RefreshMapTile()
        {
            float now = Time.unscaledTime;

            if (_coolingDown)
            {
                //Debug.Log("쿨다운 중임");
                return;
            }

            if (_isFirstRequest)
            {
                _isFirstRequest = false;
                _windowStart = now;
                _callsInWindow = 1;

                //Debug.Log("첫 호출 맵 타일 갱신");
                RequestMapTile();
                return;
            }

            if (now - _windowStart > _timeLimit)
            {
                _windowStart = now;
                _callsInWindow = 1;
            }
            else
            {
                _callsInWindow++;
                if (_callsInWindow >= _burstThreshold)
                {
                    //Debug.Log("너무 많은 요청으로 쿨다운 들어감");
                    StartCoroutine(C_Cooldown());
                    return;                         
                }
            }

            //Debug.Log("맵타일 갱신 됨");
            RequestMapTile();
        }

        // 코루틴으로 10초 블록
        private IEnumerator C_Cooldown()
        {
            _coolingDown = true;
            yield return new WaitForSecondsRealtime(_coolTime);
            _coolingDown = false;

            _windowStart = -1f;
            _callsInWindow = 0;

            //Debug.Log("쿨다운 종료");
        }

        // 실제 요청
        private void RequestMapTile()
        {
            double lon = GoogleMapUtils.UnityXToLon(transform.position.x, worldCenterLocation.longitude, zoomLevel);
            double lat = GoogleMapUtils.UnityYToLat(transform.position.z, worldCenterLocation.latitude, zoomLevel);
            var tileCenterLocation = new MapLocation(lat, lon);

            googleStaticMapService.LoadMap(
                tileCenterLocation.latitude,
                tileCenterLocation.longitude,
                zoomLevel,
                new Vector2(size, size),
                OnMapLoaded
            );
        }


        private void OnMapLoaded(Texture2D texture)
        {
            if (_renderer.material.mainTexture != null)
                Destroy(_renderer.material.mainTexture);

            _renderer.material.mainTexture = texture;
        }
    }
}