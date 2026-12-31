using TMPro;
using UnityEngine;
using UnityEngine.UI; // Text, Slider 같은 UI 컴포넌트

public class BossMarker : MonoBehaviour
{
    [SerializeField] private TextMeshPro _nameText;
    [SerializeField] private Slider _hpBar;

    public int BossId { get; private set; }
    public long DespawnAtMs { get; private set; }

    /// <summary>
    /// 보스 데이터를 받아 마커 UI를 갱신
    /// </summary>
    public void SetData(string name, int currentHp, int maxHp, int bossId = -1, long despawnAt = -1)
    {
        if (bossId != -1)
            BossId = bossId;

        if (despawnAt > 0)
            DespawnAtMs = despawnAt;

        if (_nameText != null)
            _nameText.text = name;

        if (_hpBar != null)
        {
            _hpBar.value = maxHp;
            _hpBar.value = currentHp;
        }
    }
}
