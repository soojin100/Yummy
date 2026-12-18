using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public class UILoadingWnd : MonoBehaviour
    {
        [SerializeField] Text _txtLoading;
        [SerializeField] Slider _barLoading;

        string _txtFixString = "로딩";
        float _dotTicTime = 0.4f;
        float _dotTime;
        int _dotCnt;
        int _limitDotCount = 6;

        void Update()
        {
            if (!gameObject.activeSelf) return;
            _dotTime += Time.deltaTime;
            if (_dotTime >= _dotTicTime)
            {
                _dotCnt = (++_dotCnt > _limitDotCount) ? 0 : _dotCnt;
                _dotTime -= _dotTicTime;
            }
            if (_txtLoading != null)
            {
                _txtLoading.text = _txtFixString;
                for (int n = 0; n < _dotCnt; n++)
                    _txtLoading.text += ".";
            }
        }

        public void OpenWnd()
        {
            gameObject.SetActive(true);
            if (_barLoading != null) _barLoading.value = 0;
            _dotCnt = 0;
            _dotTime = 0;
        }

        public void CloseWnd()
        {
            gameObject.SetActive(false);
        }

        public void SetLoadingRate(float rate)
        {
            if (_barLoading != null)
                _barLoading.value = rate;
        }
    }
}
