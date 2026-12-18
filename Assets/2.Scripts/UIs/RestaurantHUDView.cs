using UnityEngine;
using UnityEngine.UI;

namespace RainbowBridge
{
    public sealed class RestaurantHUDView : MonoBehaviour
    {
        [SerializeField] Text _goldText;
        [SerializeField] Text _reputationText;
        [SerializeField] Button _recipeButton;
        [SerializeField] Button _mergeButton;
        [SerializeField] Button _battleButton;
        [SerializeField] Button _moreButton;

        public Button RecipeButton => _recipeButton;
        public Button MergeButton => _mergeButton;
        public Button BattleButton => _battleButton;
        public Button MoreButton => _moreButton;

        public void SetGold(int value)
        {
            if (_goldText != null) _goldText.text = $"{value} G";
        }

        public void SetReputation(int value)
        {
            if (_reputationText != null) _reputationText.text = $"평판 {value}";
        }
    }
}
