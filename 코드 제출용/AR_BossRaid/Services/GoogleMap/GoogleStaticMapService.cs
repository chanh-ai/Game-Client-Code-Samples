using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace ProjectD.Services.GoogleMap
{
    public class GoogleStaticMapService : MonoBehaviour
    {
        private const string BASE_URL = "https://maps.googleapis.com/maps/api/staticmap?";
        private const string API_KEY = "APIKey"; //실제 APIKey 대체
        private Texture2D _cachedTexture;



        public void LoadMap(double latitude, double longitude, float zoom, Vector2 size, Action<Texture2D> onComplete)
        {
            StartCoroutine(C_LoadMap(latitude, longitude, zoom, size, onComplete));
        }

        IEnumerator C_LoadMap(double latitude, double longitude, float zoom, Vector2 size, Action<Texture2D> onComplete)
        {

            string url =
                BASE_URL +
                "center=" + latitude + "," + longitude +
                "&zoom=" + zoom +
                "&size=" + size.x + "x" + size.y +
                "&key=" + API_KEY;

            Debug.Log($"[{nameof(GoogleStaticMapService)}] : Request map texture ... {url}");

            // 캐시 조회(있으면 네트워크 스킵)
            if (GoogleMapTileCache.TryGet(url, out Texture2D cached))
            {
                Debug.Log("캐싱된 맵타일 출력");
                onComplete?.Invoke(cached);
                yield break;
            }

            // 네트워크 요청
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
            {
                yield return request.SendWebRequest();


                if (request.result != UnityWebRequest.Result.Success)
                { 
                    Debug.LogError($"[GoogleStaticMapService] Request failed: {request.error}");
                    onComplete?.Invoke(null);
                    yield break;
                }

                _cachedTexture = DownloadHandlerTexture.GetContent(request);

                // 디스크 캐시에 저장
                GoogleMapTileCache.Put(url, _cachedTexture);

                Debug.Log("새로운 맵타일 출력");
                onComplete?.Invoke(_cachedTexture);
            }
        }
    }
}