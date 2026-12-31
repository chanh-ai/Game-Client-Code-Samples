using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;             // 프로젝트에 이미 사용 중
using UnityEngine;

namespace ProjectD.Services.GoogleMap
{
    [Serializable]
    public class MapTileCacheEntry
    {
        public string Key;         // 캐시 키(= 요청 URL 전체 혹은 동일 규칙으로 만든 문자열)
        public string FilePath;    // PNG 저장 경로(절대경로)        
    }

    [Serializable]
    public class MapTileCacheIndex
    {
        public List<MapTileCacheEntry> Entries = new List<MapTileCacheEntry>();
    }

    /// <summary>
    /// 딕셔너리/구조체 사용 없이 리스트만으로 캐시 인덱스를 관리
    /// - 인덱스는 JSON( index.json )으로 저장/로드
    /// - 이미지 데이터는 PNG로 저장/로드
    /// </summary>
    public static class GoogleMapTileCache
    {

        // 모든 플랫폼 공통: 앱 전용 영구 저장소 아래에 "maptiles" 폴더 생성
        public static readonly string RootDir = Path.Combine(Application.persistentDataPath, "maptiles");
        public static readonly string IndexPath = Path.Combine(RootDir, "index.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void EnsureCacheDir()
        {
            Directory.CreateDirectory(RootDir);
            Debug.Log($"[Cache] RootDir: {RootDir}");
            Debug.Log($"[Cache] IndexPath: {IndexPath}");
        }

        private static MapTileCacheIndex _index;

        private static void EnsureLoaded()
        {
            if (_index != null) return;

            try
            {
                if (!Directory.Exists(RootDir))
                    Directory.CreateDirectory(RootDir);

                if (File.Exists(IndexPath))
                {
                    string json = File.ReadAllText(IndexPath);
                    _index = JsonConvert.DeserializeObject<MapTileCacheIndex>(json) ?? new MapTileCacheIndex();
                }
                else
                {
                    _index = new MapTileCacheIndex();
                    SaveIndex();
                }
            }
            catch
            {
                // 인덱스가 손상되었을 경우 초기화
                _index = new MapTileCacheIndex();
                SaveIndex();
            }
        }

        private static void SaveIndex()
        {
            var json = JsonConvert.SerializeObject(_index, Formatting.Indented);
            File.WriteAllText(IndexPath, json, Encoding.UTF8);
        }

        private static string GetPngPathForKey(string key)
        {
            string hash = Md5(key);
            return Path.Combine(RootDir, $"{hash}.png");
        }

        private static string Md5(string s)
        {
            using MD5 md5 = MD5.Create();
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            byte[] hash = md5.ComputeHash(bytes);
            StringBuilder sb = new StringBuilder(hash.Length * 2);
            foreach (var b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }


        public static bool TryGet(string key, out Texture2D tex)
        {
            EnsureLoaded();
            tex = null;

            // 리스트에서 같은 Key 검색
            for (int i = 0; i < _index.Entries.Count; i++)
            {
                MapTileCacheEntry e = _index.Entries[i];
                if (e != null && e.Key == key)
                {
                    if (File.Exists(e.FilePath))
                    {
                        byte[] png = File.ReadAllBytes(e.FilePath);
                        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (tex.LoadImage(png, markNonReadable: false))
                        {
                            return true;
                        }
                    }

                    // 파일이 없거나 로드 실패 시 인덱스에서 제거(깨진 캐시 청소)
                    _index.Entries.RemoveAt(i);
                    SaveIndex();
                    return false;
                }
            }
            return false;
        }


        public static void Put(string key, Texture2D tex)
        {
            EnsureLoaded();
            if (tex == null) return;

            string path = GetPngPathForKey(key);
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(path, png);

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // 동일 키 있는지 선형 탐색
            int existedIndex = -1;
            for (int i = 0; i < _index.Entries.Count; i++)
            {
                if (_index.Entries[i].Key == key)
                {
                    existedIndex = i;
                    break;
                }
            }




            MapTileCacheEntry entry = new MapTileCacheEntry
            {
                Key = key,
                FilePath = path,
            };

            if (existedIndex >= 0)
                _index.Entries[existedIndex] = entry; // 교체
            else
                _index.Entries.Add(entry);            // 추가

            SaveIndex();
        }
    }
}
