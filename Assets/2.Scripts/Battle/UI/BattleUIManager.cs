using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleUIManager : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField] private Canvas _canvas;
    [SerializeField] private RectTransform _enemyHud;
    [SerializeField, Range(.1f,.25f)] private float _topRatio = .15f;
    [SerializeField, Range(.15f,.32f)] private float _bottomRatio = .22f;
    [SerializeField] private Sprite _sampleLoot;
    [SerializeField] private Font _skillFont;
    private SkillTable.Row _pending;
    private Button _defend;
    private Text _feedback;
    private float _feedbackUntil;
    private int _feedbackFrame;

    private BattleManager _battle;
    private RectTransform _safe, _top, _bottom, _world, _allies, _enemies, _action, _result;
    private Button _attack, _special;
    private readonly List<Button> _skills = new();
    private readonly List<EnemyView> _views = new();
    private bool _ready;
    private int _lockedFrame = -1;
    private static readonly Color Selected = new Color32(255,206,93,255);
    private static readonly Color Idle = new Color32(43,60,86,255);
    public BattleUIState State { get; private set; }


    private readonly List<GuardView> _guards = new();
    private Image _portrait;
    private Text _portraitLabel;
    private Transform _commands, _skillMenu;

    private sealed class GuardView
    {
        public GuardEmployee Unit;
        public Button Icon, Card;
        public Image Face, Avatar;
        public StatBar HP, SP;
    }

    private sealed class StatBar
    {
        private readonly RectTransform _fill;
        private readonly Text _text;
        private readonly string _prefix;
        private int _value = -1;
        private int _max = -1;

        public StatBar(Transform parent, string name, string prefix = "")
        {
            var bar = parent.Find(name);
            _fill = Child(bar, "Fill");
            _text = Label(bar);
            _prefix = prefix;
        }

        public void Refresh(int value, int max)
        {
            if (value == _value && max == _max) return;
            _value = value;
            _max = max;
            _fill.anchorMax = new Vector2(max > 0 ? (float)value / max : 0, 1);
            _text.text = $"{_prefix}{value}/{max}";
        }
    }

    private sealed class EnemyView
    {
        public EnemyBase Unit;
        public Transform Anchor;
        public RectTransform Hud;
        public Image Icon;
        public StatBar HP;
        public Text Weakness;
        public bool Defeated;
    }

    private bool Interactive => _battle.Turns.Phase == BattlePhase.Allies &&
        _lockedFrame != Time.frameCount && State != BattleUIState.Executing;

    private static RectTransform Child(Transform parent, string path) => (RectTransform)parent.Find(path);
    private static Button ButtonAt(Transform parent, string path) => parent.Find(path).GetComponent<Button>();
    private static Text Label(Transform parent, string path = "Label") => parent.Find(path).GetComponent<Text>();

    private void Awake()
    {
        _battle = GetComponent<BattleManager>();
        if (!_camera || !_canvas || !_enemyHud)
        {
            Debug.LogError("BattleUIManager의 Camera, Canvas, Enemy Hud 연결을 확인하세요.");
            enabled = false;
            return;
        }

        _canvas.transform.Find("FieldInput").GetComponent<BattleFieldInput>().Owner = this;
        _world = Child(_canvas.transform,"EnemyWorldUIContainer");
        _safe = Child(_canvas.transform,"SafeArea");
        _top = Child(_safe,"TopPanel");
        _bottom = Child(_safe,"BottomPanel");
        _result = Child(_safe,"ResultPanel");
        _allies = Child(_top,"BattleStatusPanel/AllyStatusContainer");
        _enemies = Child(_top,"BattleStatusPanel/EnemyStatusContainer");
        _action = Child(_bottom,"ActionPanel");
        _portrait = _action.Find("SelectedEmployeePortrait").GetComponent<Image>();
        _portraitLabel = Label(_portrait.transform);
        _commands = _action.Find("CommandMenu");
        _skillMenu = _action.Find("SkillMenu");
        _attack = ButtonAt(_action,"CommandMenu/NormalAttackButton");
        _special = ButtonAt(_action,"CommandMenu/SpecialAttackButton");
        _attack.onClick.AddListener(Attack);
        _defend = ButtonAt(_commands, "DefenseButton");
        _defend.onClick.AddListener(() =>
        {
            if (Interactive && State == BattleUIState.CommandSelect && _battle.Turns.CanAct(_battle.Allies.Selected))
                Execute(null, true);
        });
        if (!_skillFont)
            _skillFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 24);
        if (_skillFont) _portraitLabel.font = _skillFont;
        _feedback = Instantiate(Label(_top,"BattleStatusPanel/PhaseText"), _safe);
        _feedback.name = "BattleFeedback";
        _feedback.raycastTarget = false;
        _feedback.alignment = TextAnchor.MiddleCenter;
        _feedback.color = Selected;
        _feedback.gameObject.AddComponent<Outline>();
        _feedback.resizeTextForBestFit = true;
        _feedback.resizeTextMaxSize = 28;
        _feedback.resizeTextMinSize = 9;
        var banner = _feedback.rectTransform;
        banner.anchorMin = new Vector2(.05f, 1 - _topRatio - .08f);
        banner.anchorMax = new Vector2(.95f, 1 - _topRatio);
        banner.offsetMin = banner.offsetMax = Vector2.zero;
        _feedback.text = "";
        _special.onClick.AddListener(() =>
        {
            if (Interactive && _battle.Turns.CanAct(_battle.Allies.Selected))
            {
                _pending = null;
                BindSkills(_battle.Allies.Selected);
                State = BattleUIState.SkillSelect;
            }
        });
        ButtonAt(_action,"SkillMenu/SpecialAttackBackButton").onClick.AddListener(() =>
        {
            if (Interactive) State = BattleUIState.CommandSelect;
        });
        ButtonAt(_result,"Confirm").onClick.AddListener(_battle.Confirm);
        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        _safe.gameObject.SetActive(visible);
        _world.gameObject.SetActive(visible);
    }

    public void ResetEncounter()
    {
        if (!_ready) return;
        SetVisible(false);
        foreach (var guard in _guards)
        {
            guard.Icon.onClick.RemoveAllListeners();
            guard.Card.onClick.RemoveAllListeners();
        }
        foreach (var view in _views)
        {
            Destroy(view.Icon.gameObject);
            Destroy(view.Hud.gameObject);
        }
        foreach (var skill in _skills)
            Destroy(skill.gameObject);
        _guards.Clear();
        _views.Clear();
        _skills.Clear();
        _feedbackUntil = 0;
        _pending = null;
        _ready = false;
        _lockedFrame = -1;
        State = BattleUIState.CommandSelect;
    }

    private void Bind()
    {
        _ready = true;
        SetVisible(true);
        BindGuards();
        BindEnemies();

    }

    private void BindGuards()
    {
        for (int i = 0; i < _battle.Allies.Members.Count; i++)
        {
            var guard = _battle.Allies.Members[i];
            var icon = ButtonAt(_allies, "Guard" + i);
            var card = ButtonAt(_bottom, "EmployeeStatusContainer/Guard" + i);
            icon.onClick.AddListener(() => Select(guard));
            card.onClick.AddListener(() => Select(guard));
            _guards.Add(new GuardView
            {
                Unit = guard, Icon = icon, Card = card,
                Face = icon.transform.Find("Portrait").GetComponent<Image>(),
                Avatar = card.transform.Find("Portrait").GetComponent<Image>(),
                HP = new StatBar(card.transform, "HP", "HP "),
                SP = new StatBar(card.transform, "SP", "SP ")
            });
        }
    }

    private void BindEnemies()
    {
        var units = _battle.Enemies.Members;
        for (int i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            var icon = Instantiate(Child(_enemies,"Template"),_enemies);
            icon.name = "Enemy_" + unit.GetInstanceID();
            icon.anchorMin = icon.anchorMax = new Vector2((i+.5f)/units.Count,.5f);
            icon.sizeDelta = Vector2.one * Mathf.Min(48, 250f/units.Count);
            icon.gameObject.SetActive(true);
            var hud = Instantiate(_enemyHud,_world);
            hud.name = icon.name;
            var badge = hud.Find("Weakness").GetComponent<Image>();
            badge.sprite = null;
            badge.color = Idle;
            var text = Label(badge.transform);
            text.color = Color.white;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 7;
            _views.Add(new EnemyView { Unit = unit, Anchor = unit.transform.Find("UIAnchor"),
                Weakness = text, Icon = icon.GetComponent<Image>(), Hud = hud, HP = new StatBar(hud, "HP") });
        }
    }

    private void BindSkills(GuardEmployee guard)
    {
        foreach (var old in _skills)
        {
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }
        _skills.Clear();
        var slots = Child(_skillMenu, "SkillButtonContainer");
        int count = guard.Skills.Length;
        for (int i = 0; i < count; i++)
        {
            var skill = guard.Skills[i];
            var rect = Instantiate(Child(slots,"Template"),slots);
            rect.name = "Skill" + skill.ID;
            rect.anchorMin = new Vector2((i+.02f)/count,.1f);
            rect.anchorMax = new Vector2((i+.98f)/count,.9f);
            rect.gameObject.SetActive(true);
            var label = Label(rect);
            if (_skillFont) label.font = _skillFont;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 8;
            label.text = $"{skill.Name}\n{skill.SPCost} SP";
            var button = rect.GetComponent<Button>();
            button.interactable = guard.Stats.SP >= skill.SPCost;
            button.onClick.AddListener(() =>
            {
                if (!Interactive || State != BattleUIState.SkillSelect || !button.interactable ||
                    _battle.Allies.Selected != guard) return;
                if (skill.TargetType == SkillTarget.SingleEnemy)
                {
                    _pending = skill;
                    _battle.SelectEnemy(null);
                    State = BattleUIState.TargetSelect;
                }
                else Execute(skill);
            });
            _skills.Add(button);
        }
    }

    public void ShowFeedback(string message)
    {
        if (_feedbackFrame != Time.frameCount) _feedback.text = "";
        _feedbackFrame = Time.frameCount;
        if (!_feedback.text.Contains(message))
            _feedback.text += (_feedback.text.Length == 0 ? "" : "   ") + message;
        _feedbackUntil = Time.unscaledTime + 1.1f;
    }

    private void Select(GuardEmployee guard)
    {
        if (!Interactive || !_battle.Turns.CanAct(guard)) return;
        _pending = null;
        _battle.SelectGuard(guard);
        State = BattleUIState.CommandSelect;
    }

    public void Pick(Vector2 point)
    {
        if (!_ready || !Interactive || !_camera.pixelRect.Contains(point) ||
            !Physics.Raycast(_camera.ScreenPointToRay(point),out var hit)) return;

        var guard = hit.collider.GetComponentInParent<GuardEmployee>();
        if (guard) Select(guard);
        var enemy = hit.collider.GetComponentInParent<EnemyBase>();
        if (!enemy || !enemy.Stats.Alive || State == BattleUIState.SkillSelect) return;
        _battle.SelectEnemy(enemy);
        if (State == BattleUIState.TargetSelect && _battle.CanAttack)
            Execute(_pending);
    }

    private void Attack()
    {
        if (!Interactive || !_battle.Turns.CanAct(_battle.Allies.Selected)) return;
        _pending = null;
        if (!_battle.CanAttack)
        {
            State = State == BattleUIState.TargetSelect ? BattleUIState.CommandSelect : BattleUIState.TargetSelect;
            return;
        }
        Execute(null);
    }

    private void Execute(SkillTable.Row skill, bool defend = false)
    {
        _pending = null;
        _lockedFrame = Time.frameCount;
        State = BattleUIState.Executing;
        if (defend) _battle.Defend();
        else _battle.UseSkill(skill);
    }

    private void LateUpdate()
    {
        var phase = _battle.Turns.Phase;
        if (phase == BattlePhase.Idle || phase == BattlePhase.Closed)
        {
            SetVisible(false);
            return;
        }
        if (!_ready) Bind();

        _feedback.gameObject.SetActive(Time.unscaledTime < _feedbackUntil);
        UpdateLayout();
        UpdatePhase(phase);
        UpdateGuards();
        UpdateCommands();
        UpdateEnemies();
    }

    private void UpdateLayout()
    {
        Vector2 screen = new Vector2(Screen.width,Screen.height);
        _safe.anchorMin = Screen.safeArea.min / screen;
        _safe.anchorMax = Screen.safeArea.max / screen;
        _top.anchorMin = new Vector2(0,1-_topRatio);
        _bottom.anchorMax = new Vector2(1,_bottomRatio);
        Rect viewport = new Rect(_safe.anchorMin,_safe.anchorMax - _safe.anchorMin);
        viewport.y += viewport.height * _bottomRatio;
        viewport.height *= 1 - _bottomRatio - _topRatio;
        if (_camera.rect != viewport) _camera.rect = viewport;
    }

    private void UpdatePhase(BattlePhase phase)
    {
        bool result = phase == BattlePhase.Result;
        if (result) State = BattleUIState.Result;
        else if (phase == BattlePhase.Enemies) State = BattleUIState.Executing;
        else if (State == BattleUIState.Executing && _lockedFrame != Time.frameCount)
            State = BattleUIState.CommandSelect;

        _result.gameObject.SetActive(result);
        _action.gameObject.SetActive(!result);
        if (result)
            Label(_result,"Title").text = _battle.Result.Outcome == BattleResultType.Victory ? "VICTORY" : "DEFEAT";

        bool alliesTurn = phase == BattlePhase.Allies;
        Label(_top,"BattleStatusPanel/PhaseText").text = result ? "RESULT" :
            alliesTurn ? "ALLY TURN" : "ENEMY TURN";
        _allies.GetComponent<Image>().color = alliesTurn ? new Color32(27,110,104,255) : Idle;
        _enemies.GetComponent<Image>().color = phase == BattlePhase.Enemies ? new Color32(157,54,75,255) : Idle;
    }

    private static void SetAlpha(Image image, float alpha)
    {
        var tint = image.color;
        tint.a = alpha;
        image.color = tint;
    }

    private void UpdateGuards()
    {
        var selected = _battle.Allies.Selected;
        foreach (var view in _guards)
        {
            var guard = view.Unit;
            bool available = Interactive && _battle.Turns.CanAct(guard);
            view.Icon.interactable = view.Card.interactable = available;
            view.Icon.image.color = view.Card.image.color = guard == selected ? Selected : Idle;
            float alpha = !guard.Stats.Alive ? .12f : available ? 1 : .38f;
            SetAlpha(view.Face, alpha);
            SetAlpha(view.Avatar, alpha);
            view.HP.Refresh(guard.Stats.HP, guard.Stats.Base.MaxHP);
            view.SP.Refresh(guard.Stats.SP, guard.Stats.Base.MaxSP);
            if (selected != guard) continue;
            _portrait.sprite = view.Avatar.sprite;
            _portrait.color = view.Avatar.color;
            _portraitLabel.text = guard.Label;
        }
        if (!selected)
        {
            _portrait.color = Idle;
            _portraitLabel.text = "-";
        }
        Ring("AllyRing", selected && State != BattleUIState.Result ? selected.transform : null);
    }

    private void UpdateCommands()
    {
        var selected = _battle.Allies.Selected;
        bool skills = State == BattleUIState.SkillSelect;
        _commands.gameObject.SetActive(!skills);
        _portrait.gameObject.SetActive(!skills);
        _skillMenu.gameObject.SetActive(skills);
        _attack.interactable = Interactive && _battle.Turns.CanAct(selected);
        _special.interactable = _attack.interactable && selected.Skills.Length > 0;
        _defend.interactable = _attack.interactable && State == BattleUIState.CommandSelect;
        Label(_attack.transform).text = State == BattleUIState.TargetSelect ? "PICK TARGET\n(CANCEL)" : "ATTACK";
        if (skills && selected)
            for (int i = 0; i < _skills.Count; i++)
                _skills[i].interactable = Interactive && selected.Stats.SP >= selected.Skills[i].SPCost;
    }

    private void UpdateEnemies()
    {
        bool alliesTurn = _battle.Turns.Phase == BattlePhase.Allies;
        var target = _battle.Enemies.Selected;
        Ring("EnemyRing",target && alliesTurn ? target.transform : null);
        foreach (var view in _views)
        {
            if (view.Defeated) continue;
            var stats = view.Unit.Stats;
            if (!stats.Alive)
            {
                view.Defeated = true;
                view.Hud.gameObject.SetActive(false);
                view.Icon.color = _sampleLoot ? Color.white : Selected;
                view.Icon.sprite = _sampleLoot;
                if (_sampleLoot) view.Icon.rectTransform.localRotation = Quaternion.identity;
                else Label(view.Icon.transform).text = "$";
                continue;
            }
            var known = _battle.Knowledge.Find(view.Unit);
            if (known != null)
                view.Weakness.text = known.Weakness switch
                {
                    AttributeType.Sharp => "SH",
                    AttributeType.Squishy => "SQ",
                    AttributeType.Damp => "DA",
                    AttributeType.Fluffy => "FL",
                    AttributeType.Hard => "HA",
                    _ => "?"
                };
            view.Icon.color = target == view.Unit && alliesTurn ? Selected : new Color32(241,86,91,255);
            if (view.Anchor && Place(view.Hud,view.Anchor.position))
                view.HP.Refresh(stats.HP, stats.Base.MaxHP);
            else view.Hud.gameObject.SetActive(false);
        }
    }

    private bool Place(RectTransform r, Vector3 position)
    {
        Vector3 p = _camera.WorldToScreenPoint(position);
        if (p.z <= 0 || !_camera.pixelRect.Contains(p)) return false;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_world,p,null,out var local);
        r.localPosition = local;
        r.gameObject.SetActive(true);
        return true;
    }

    private void Ring(string name, Transform unit)
    {
        var ring = Child(_world,name);
        if (!unit || !Place(ring,unit.position))
        {
            ring.gameObject.SetActive(false);
            return;
        }
        float diameter = Vector3.Distance(_camera.WorldToScreenPoint(unit.position),
            _camera.WorldToScreenPoint(unit.position + _camera.transform.right * 1.55f)) / _canvas.scaleFactor;
        ring.sizeDelta = new Vector2(diameter,diameter * .62f);
    }
}
